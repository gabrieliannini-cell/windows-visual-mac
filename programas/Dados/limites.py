"""Coleta os limites de uso do Claude Code e grava um JSON pequeno para o widget.

Uso:
  python limites.py                 loop: coleta a cada 90 s
  python limites.py --uma-vez       uma coleta e sai
  python limites.py --sair          encerra a instância em execução
  python limites.py --teste         asserts das funções puras
"""
import argparse
import ctypes
import json
import os
import shutil
import subprocess
import sys
import time
from datetime import datetime
from pathlib import Path

PASTA = Path(__file__).resolve().parent
LOG = PASTA / "limites.log"
CLAUDE_JSON = Path.home() / ".claude.json"
WINDOWS = os.name == "nt"
if WINDOWS:
    SAIDA_PADRAO = Path(os.environ["LOCALAPPDATA"]) / "VisualMac" / "dados" / "limites.json"
else:  # Linux: ${XDG_DATA_HOME:-~/.local/share}/visual-mac/dados
    SAIDA_PADRAO = Path(os.environ.get("XDG_DATA_HOME") or Path.home() / ".local" / "share") / "visual-mac" / "dados" / "limites.json"
INTERVALO_S = 90
TIMEOUT_S = 60
MAX_LINHAS_LOG = 200
ARGS_USAGE = ["-p", "/usage", "--output-format", "json", "--setting-sources", "",
              "--strict-mcp-config", "--no-session-persistence"]
CREATE_NO_WINDOW = 0x08000000 if WINDOWS else 0
NOME_MUTEX = "Local\\LimitesClaudeWidget"
NOME_EVENTO = "Local\\LimitesClaudeWidgetSair"
ERROR_ALREADY_EXISTS = 183
EVENT_MODIFY_STATE = 0x0002

if WINDOWS:
    k32 = ctypes.WinDLL("kernel32", use_last_error=True)
    # Sem isso o ctypes trunca handles de 64 bits para int de 32 bits.
    k32.CreateMutexW.restype = ctypes.c_void_p
    k32.CreateEventW.restype = ctypes.c_void_p
    k32.OpenEventW.restype = ctypes.c_void_p
    k32.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_uint32]
    k32.WaitForSingleObject.restype = ctypes.c_uint32
    k32.SetEvent.argtypes = [ctypes.c_void_p]
    k32.CloseHandle.argtypes = [ctypes.c_void_p]


def registrar(msg):
    """Acrescenta uma linha ao log, mantendo só as últimas 200."""
    linhas = LOG.read_text(encoding="utf-8").splitlines() if LOG.exists() else []
    linhas.append(f"{datetime.now():%Y-%m-%d %H:%M:%S} {msg}")
    LOG.write_text("\n".join(linhas[-MAX_LINHAS_LOG:]) + "\n", encoding="utf-8")


def custo_detectado(dados):
    """True se a saída do /usage trouxer custo ou tokens de saída (virou pergunta paga)."""
    if isinstance(dados, dict):
        for chave, valor in dados.items():
            if (chave in ("total_cost_usd", "output_tokens")
                    and isinstance(valor, (int, float)) and valor > 0):
                return True
            if custo_detectado(valor):
                return True
        return False
    if isinstance(dados, list):
        return any(custo_detectado(x) for x in dados)
    return False


def extrair_cache(dados):
    """Devolve a chave cachedUsageUtilization, ou None se faltar."""
    cache = dados.get("cachedUsageUtilization") if isinstance(dados, dict) else None
    return cache if isinstance(cache, dict) else None


def primeiro(d, *chaves):
    """Primeiro valor não-None entre as chaves."""
    for c in chaves:
        if d.get(c) is not None:
            return d[c]
    return None


def montar_janelas(cache):
    """Converte o cache do Claude no formato do widget."""
    uso = cache.get("utilization") or {}
    limits = uso.get("limits")
    janelas = []
    if limits:
        for item in limits:
            scope = item.get("scope")
            modelo = scope.get("model") if isinstance(scope, dict) else None
            janela = {
                "tipo": item.get("kind"),
                "usado": primeiro(item, "percent_precise", "percent"),
                "renova": item.get("resets_at"),
            }
            if isinstance(modelo, dict) and modelo.get("display_name"):
                janela["nome"] = modelo["display_name"]
            janelas.append(janela)
    else:
        # Formato antigo: five_hour e seven_day direto em utilization.
        for chave, tipo in (("five_hour", "session"), ("seven_day", "weekly_all")):
            x = uso.get(chave) or {}
            janelas.append({
                "tipo": tipo,
                "usado": primeiro(x, "utilization_precise", "utilization"),
                "renova": x.get("resets_at"),
            })
    return janelas


def ultimo_atualizado(caminho):
    """Valor de 'atualizado' do JSON anterior, ou 0."""
    try:
        valor = json.loads(caminho.read_text(encoding="utf-8")).get("atualizado")
    except (OSError, ValueError, AttributeError):
        return 0
    return valor if isinstance(valor, (int, float)) else 0


def gravar(caminho, dados):
    """Grava via .tmp + os.replace, para o widget nunca ler arquivo pela metade."""
    caminho.parent.mkdir(parents=True, exist_ok=True)
    tmp = caminho.with_name(caminho.name + ".tmp")
    tmp.write_text(json.dumps(dados, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(tmp, caminho)


def achar_claude():
    exe = shutil.which("claude")
    if exe:
        return exe
    alt = Path.home() / ".local" / "bin" / ("claude.exe" if WINDOWS else "claude")
    return str(alt) if alt.exists() else None


def coletar(caminho):
    """Uma coleta. Devolve True se gravou o JSON novo."""
    exe = achar_claude()
    if not exe:
        registrar("claude não encontrado; mantendo JSON anterior")
        return False
    try:
        r = subprocess.run([exe, *ARGS_USAGE], stdin=subprocess.DEVNULL,
                           capture_output=True, text=True, encoding="utf-8",
                           errors="replace", timeout=TIMEOUT_S,
                           creationflags=CREATE_NO_WINDOW, cwd=PASTA)
    except subprocess.TimeoutExpired:
        registrar("timeout no /usage; mantendo JSON anterior")
        return False
    except OSError:
        registrar("falha ao executar claude; mantendo JSON anterior")
        return False

    try:
        saida = json.loads(r.stdout)
    except ValueError:
        saida = None
    # /usage é local e custa 0. Se virou pergunta paga, para de vez.
    if saida is not None and custo_detectado(saida):
        registrar("ALERTA: /usage gerou custo; programa parado")
        sys.exit(3)
    if r.returncode != 0:
        registrar(f"/usage saiu com código {r.returncode}; mantendo JSON anterior")
        return False

    try:
        dados = json.loads(CLAUDE_JSON.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        registrar("não li o cache do Claude; mantendo JSON anterior")
        return False
    cache = extrair_cache(dados)
    if cache is None:
        registrar("cache ausente; mantendo JSON anterior")
        return False
    novo = cache.get("fetchedAtMs")
    if not isinstance(novo, (int, float)) or novo <= ultimo_atualizado(caminho):
        registrar("cache não avançou; mantendo JSON anterior")
        return False
    janelas = montar_janelas(cache)
    if not janelas:
        registrar("cache sem janelas; mantendo JSON anterior")
        return False
    gravar(caminho, {"atualizado": novo, "janelas": janelas})
    registrar(f"ok: {len(janelas)} janelas gravadas")
    return True


def coletar_seguro(caminho):
    """Coleta sem deixar exceção derrubar o loop."""
    try:
        return coletar(caminho)
    except Exception as e:
        registrar(f"erro inesperado: {type(e).__name__}; mantendo JSON anterior")
        return False


def testes():
    cache = {"fetchedAtMs": 1, "utilization": {"limits": [
        {"kind": "five_hour", "percent": 40, "percent_precise": 40.5,
         "resets_at": "R1", "scope": None}]}}
    assert montar_janelas(cache) == [{"tipo": "five_hour", "usado": 40.5, "renova": "R1"}]

    cache["utilization"]["limits"][0]["scope"] = {"model": {"display_name": "Opus"}}
    assert montar_janelas(cache)[0]["nome"] == "Opus"

    sem_limits = {"utilization": {
        "five_hour": {"utilization": 10, "resets_at": "A"},
        "seven_day": {"utilization_precise": 20.5, "utilization": 20, "resets_at": "B"}}}
    assert montar_janelas(sem_limits) == [
        {"tipo": "session", "usado": 10, "renova": "A"},
        {"tipo": "weekly_all", "usado": 20.5, "renova": "B"}]

    assert extrair_cache({}) is None
    assert extrair_cache({"cachedUsageUtilization": {"fetchedAtMs": 5}}) == {"fetchedAtMs": 5}

    assert not custo_detectado({"total_cost_usd": 0, "output_tokens": 0, "result": "x"})
    assert custo_detectado({"total_cost_usd": 0.02})
    assert custo_detectado([{"usage": {"output_tokens": 3}}])


def main():
    p = argparse.ArgumentParser(description="Grava os limites de uso do Claude para um widget.")
    p.add_argument("--uma-vez", action="store_true", help="uma coleta e sai")
    p.add_argument("--saida", type=Path, default=SAIDA_PADRAO, help="caminho do limites.json")
    p.add_argument("--teste", action="store_true", help="roda os asserts e sai")
    p.add_argument("--sair", action="store_true", help="encerra a instância em execução")
    args = p.parse_args()

    if args.teste:
        testes()
        print("teste ok")
        return 0

    if args.sair:
        if not WINDOWS:
            print("no Linux: systemctl --user stop visual-mac-limites")
            return 1
        evento = k32.OpenEventW(EVENT_MODIFY_STATE, False, NOME_EVENTO)
        if not evento:
            print("nenhuma instância em execução")
            return 1
        k32.SetEvent(evento)
        k32.CloseHandle(evento)
        print("sinal de saída enviado")
        return 0

    # Instância única: o mutex some quando o processo termina. No Linux, o systemd garante isso.
    if WINDOWS:
        k32.SetProcessShutdownParameters(0x100, 0)  # fecha por último: um reinício cancelado no meio não derruba o script
        k32.CreateMutexW(None, False, NOME_MUTEX)
        if ctypes.get_last_error() == ERROR_ALREADY_EXISTS:
            print("já existe uma instância em execução")
            return 1

    if args.uma_vez:
        return 0 if coletar_seguro(args.saida) else 1

    if WINDOWS:
        evento = k32.CreateEventW(None, True, False, NOME_EVENTO)
    registrar("iniciado")
    while True:
        inicio = time.monotonic()
        coletar_seguro(args.saida)
        # Completa 90 s desde o início da coleta, mas acorda na hora se --sair sinalizar o evento.
        if not WINDOWS:
            time.sleep(max(0, INTERVALO_S - time.monotonic() + inicio))
        elif k32.WaitForSingleObject(evento, max(0, int((INTERVALO_S - time.monotonic() + inicio) * 1000))) == 0:
            registrar("encerrado por --sair")
            return 0


if __name__ == "__main__":
    sys.exit(main())
