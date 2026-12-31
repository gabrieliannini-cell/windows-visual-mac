"""Grava uso de CPU, GPU e memória, e a temperatura, para o widget "Consumo".

Uso:
  python consumo.py            loop: grava a cada 3 s
  python consumo.py --sair     encerra a instância em execução
  python consumo.py --teste    asserts e uma leitura real

A temperatura vem do log do ThrottleStop (caixa "Log File" marcada), gravado a cada 60 s.
Sem ele, o widget mostra um traço.
"""
import ctypes
import glob
import json
import os
import re
import sys
import time
from collections import defaultdict
from ctypes import wintypes as w
from pathlib import Path

SAIDA = Path(os.environ["LOCALAPPDATA"]) / "VisualMac/dados/consumo.json"
LOGS_TS = os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\WinGet\Packages\TechPowerUp.ThrottleStop_*\Logs\*.txt")
INTERVALO_S = 3
IDADE_MAX_LOG_S = 150
NOME = "Local\\ConsumoWidget"
MOTOR = re.compile(r"luid_\w+?_phys_\d+_eng_\d+")

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.CreateMutexW.restype = k32.CreateEventW.restype = k32.OpenEventW.restype = w.HANDLE
k32.WaitForSingleObject.argtypes = [w.HANDLE, w.DWORD]
k32.SetEvent.argtypes = [w.HANDLE]
pdh = ctypes.WinDLL("pdh")
pdh.PdhAddEnglishCounterW.argtypes = [w.HANDLE, w.LPCWSTR, ctypes.c_void_p, ctypes.POINTER(w.HANDLE)]
pdh.PdhCollectQueryData.argtypes = [w.HANDLE]
pdh.PdhGetFormattedCounterArrayW.argtypes = [w.HANDLE, w.DWORD, ctypes.POINTER(w.DWORD),
                                             ctypes.POINTER(w.DWORD), ctypes.c_void_p]


class Item(ctypes.Structure):
    _fields_ = [("nome", w.LPWSTR), ("status", w.DWORD), ("valor", ctypes.c_double)]


class Memoria(ctypes.Structure):
    _fields_ = [("tam", w.DWORD), ("pct", w.DWORD)] + [(f"c{i}", ctypes.c_uint64) for i in range(7)]


def contador(consulta, caminho):
    c = w.HANDLE()
    r = pdh.PdhAddEnglishCounterW(consulta, caminho, None, ctypes.byref(c))
    return None if r else c


def ler(c):
    """[(instância, valor)] do contador; vazio se ele falhar."""
    if not c:
        return []
    tam, n = w.DWORD(), w.DWORD()
    pdh.PdhGetFormattedCounterArrayW(c, 0x200, ctypes.byref(tam), ctypes.byref(n), None)
    if not tam.value:
        return []
    buf = ctypes.create_string_buffer(tam.value)
    if pdh.PdhGetFormattedCounterArrayW(c, 0x200, ctypes.byref(tam), ctypes.byref(n), buf):
        return []
    itens = ctypes.cast(buf, ctypes.POINTER(Item))
    return [(itens[i].nome, itens[i].valor) for i in range(n.value) if itens[i].status <= 1]


def uso_gpu(itens):
    """Soma os processos por motor e devolve o motor mais ocupado, como o Gerenciador de Tarefas."""
    motores = defaultdict(float)
    for nome, valor in itens:
        m = MOTOR.search(nome)
        if m:
            motores[m[0]] += valor
    return min(100.0, max(motores.values())) if motores else None


def extrair_temp(texto):
    """Média das últimas 10 leituras do log, achando a coluna TEMP pelo cabeçalho."""
    col, temps = None, []
    for linha in texto.splitlines():
        t = linha.split()
        if "TEMP" in t and col is None:  # o log também escreve TEMP no fim da linha quando a CPU limita por calor
            col = t.index("TEMP")
        elif col is not None and len(t) > col + 1:  # +1: ignora linha cortada no meio
            try:
                v = float(t[col])
            except ValueError:
                continue
            if 1 <= v <= 115:
                temps.append(v)
    ultimas = temps[-10:]
    return sum(ultimas) / len(ultimas) if ultimas else None


def ler_temp():
    try:
        arq = max(glob.glob(LOGS_TS), key=os.path.getmtime, default=None)
        if not arq or time.time() - os.path.getmtime(arq) > IDADE_MAX_LOG_S:
            return None
        with open(arq, "rb") as f:
            cabecalho = f.readline()
            f.seek(max(f.tell(), os.path.getsize(arq) - 2048))
            return extrair_temp((cabecalho + f.read()).decode("latin-1"))
    except OSError:
        return None


def gravar(dados):
    SAIDA.parent.mkdir(parents=True, exist_ok=True)
    tmp = SAIDA.with_suffix(".tmp")
    tmp.write_text(json.dumps(dados), encoding="utf-8")
    os.replace(tmp, SAIDA)


def abrir():
    q = w.HANDLE()
    if pdh.PdhOpenQueryW(None, None, ctypes.byref(q)):
        raise OSError("PDH: falha ao abrir")
    cpu = contador(q, r"\Processor Information(_Total)\% Processor Time")
    gpu = contador(q, r"\GPU Engine(*)\Utilization Percentage")
    pdh.PdhCollectQueryData(q)
    return q, cpu, gpu


def medir(q, cpu, gpu):
    pdh.PdhCollectQueryData(q)
    mem = Memoria(tam=ctypes.sizeof(Memoria))
    k32.GlobalMemoryStatusEx(ctypes.byref(mem))
    c = ler(cpu)
    return {"atualizado": int(time.time() * 1000), "cpu": c[0][1] if c else None,
            "gpu": uso_gpu(ler(gpu)), "mem": mem.pct, "temp": ler_temp()}


def teste():
    log = "DATE TIME C0% TEMP VID\n2026-12-24 17:00:00 20.1 60 0.9\n2026-12-24 17:00:01 20.1 70 0.9\n2026 17 20 9"
    assert extrair_temp(log) == 65 and extrair_temp("") is None
    assert extrair_temp(log.replace("VID\n", "VID\nTEMP\n")) == 65  # aviso de calor não é cabeçalho
    a, b = "luid_0x0_0x1_phys_0_eng_0_engtype_3D", "luid_0x0_0x1_phys_0_eng_1_engtype_Copy"
    assert uso_gpu([("pid_1_" + a, 30), ("pid_2_" + a, 20), ("pid_1_" + b, 40)]) == 50
    assert uso_gpu([]) is None
    contadores = abrir()
    time.sleep(2)
    d = medir(*contadores)
    assert 0 <= d["cpu"] <= 100 and 0 < d["mem"] <= 100
    print("teste ok", d)


def main():
    if "--teste" in sys.argv:
        return teste()
    if "--sair" in sys.argv:
        evento = k32.OpenEventW(2, False, NOME + "Sair")
        print("sinal enviado" if evento and k32.SetEvent(evento) else "nenhuma instância em execução")
        return
    k32.SetProcessShutdownParameters(0x100, 0)  # fecha por último: um reinício cancelado no meio não derruba o script
    ctypes.set_last_error(0)
    k32.CreateMutexW(None, False, NOME)
    if ctypes.get_last_error() == 183:  # já existe uma instância
        return
    evento = k32.CreateEventW(None, True, False, NOME + "Sair")
    contadores = abrir()
    while k32.WaitForSingleObject(evento, INTERVALO_S * 1000) != 0:
        try:
            gravar(medir(*contadores))
        except OSError:
            pass  # arquivo em uso: tenta na próxima volta


if __name__ == "__main__":
    main()
