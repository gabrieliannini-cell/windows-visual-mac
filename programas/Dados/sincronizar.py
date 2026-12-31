"""Sincroniza agendas iCal do Google Calendar para o calendário e a agenda (só biblioteca padrão).

Uso: python sincronizar.py [--endereco CAMINHO] [--saida CAMINHO]
Endereços: um por linha, "Nome | #cor | URL" ou só a URL. Linhas vazias e "#..." são ignoradas.
Só lê. O endereço secreto nunca é impresso nem gravado.
"""
import argparse
import datetime as dt
import json
import os
import re
import sys
import tempfile
import urllib.error
import urllib.parse
import urllib.request
from calendar import monthrange

try:
    from zoneinfo import ZoneInfo
except ImportError:  # pragma: no cover
    ZoneInfo = None

FUSO = "America/Sao_Paulo"
try:
    SP = ZoneInfo(FUSO)
except Exception:  # ponytail: sem tzdata usa -03 fixo (Brasil sem horário de verão desde 2019)
    SP = dt.timezone(dt.timedelta(hours=-3))
LIMITE_BYTES = 10 * 1024 * 1024
TIMEOUT = 15
HOST = "calendar.google.com"
ENDERECO_PADRAO = os.path.join(os.path.expanduser("~"), "Agenda", "endereco.txt")
SAIDA_PADRAO = os.path.join(os.environ.get("LOCALAPPDATA", "."), "VisualMac", "dados", "eventos.json")
CORES = ["#0A84FF", "#FF375F", "#30D158", "#FF9F0A", "#BF5AF2", "#64D2FF"]
DIAS = {"MO": 0, "TU": 1, "WE": 2, "TH": 3, "FR": 4, "SA": 5, "SU": 6}


# ---------- endereços ----------

def ler_enderecos(caminho):
    if not os.path.exists(caminho):
        return []
    out = []
    with open(caminho, encoding="utf-8-sig") as f:
        linhas = [l.strip() for l in f]
    for linha in linhas:
        if not linha or linha.startswith("#"):
            continue
        partes = [p.strip() for p in linha.split("|")]
        if len(partes) == 3:
            nome, cor, url = partes
        elif len(partes) == 1:
            nome, cor, url = "", "", partes[0]
        else:
            raise ValueError("linha inválida (use 'Nome | #cor | URL' ou só a URL)")
        i = len(out)
        cor = cor if re.fullmatch(r"#[0-9A-Fa-f]{6}", cor or "") else CORES[i % len(CORES)]
        out.append((nome or f"Agenda {i + 1}", cor, url))
    return out


class _SoCalendario(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        partes = urllib.parse.urlsplit(newurl)
        if partes.scheme != "https" or partes.hostname != HOST:
            raise urllib.error.URLError("redirecionamento recusado")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def baixar(url):
    partes = urllib.parse.urlsplit(url)
    if partes.scheme != "https" or partes.hostname != HOST:
        raise ValueError("endereço recusado: só https em calendar.google.com")
    opener = urllib.request.build_opener(_SoCalendario)
    with opener.open(url, timeout=TIMEOUT) as r:
        dados = r.read(LIMITE_BYTES + 1)
    if len(dados) > LIMITE_BYTES:
        raise ValueError("resposta maior que 10 MB")
    return dados.decode("utf-8", "replace")


# ---------- iCal ----------

def zona(nome):
    try:
        return ZoneInfo(nome) if ZoneInfo and nome else None
    except Exception:
        return None


def ler_data(valor, params):
    """Retorna (datetime local naive em SP, é_dia_inteiro)."""
    if params.get("VALUE") == "DATE" or re.fullmatch(r"\d{8}", valor):
        return dt.datetime.strptime(valor[:8], "%Y%m%d"), True
    naive = dt.datetime.strptime(valor.rstrip("Z"), "%Y%m%dT%H%M%S")
    if valor.endswith("Z"):
        aware = naive.replace(tzinfo=dt.timezone.utc)
    elif zona(params.get("TZID")):
        aware = naive.replace(tzinfo=zona(params["TZID"]))
    else:
        if params.get("TZID") not in (None, FUSO):
            print(f"Aviso: fuso {params['TZID']} desconhecido; usei a hora como está. Instale: pip install tzdata")
        return naive, False  # sem fuso: hora de São Paulo
    return aware.astimezone(SP).replace(tzinfo=None), False


def linhas_ical(texto):
    out = []
    for l in texto.splitlines():
        if l[:1] in (" ", "\t") and out:
            out[-1] += l[1:]
        elif l:
            out.append(l)
    return out


def desescapar(v):
    return re.sub(r"\\(.)", lambda m: "\n" if m.group(1) in "nN" else m.group(1), v)


def eventos_de(texto):
    blocos, atual = [], None
    for l in linhas_ical(texto):
        if l == "BEGIN:VEVENT":
            atual = {}
        elif l == "END:VEVENT":
            if atual is not None:
                blocos.append(atual)
            atual = None
        elif atual is not None and ":" in l:
            nome_params, valor = l.split(":", 1)
            campos = nome_params.split(";")
            params = {}
            for p in campos[1:]:
                if "=" in p:
                    k, v = p.split("=", 1)
                    params[k.upper()] = v.strip('"')
            atual.setdefault(campos[0].upper(), []).append((params, valor))
    return blocos


def valor(ev, nome):
    """Primeiro valor de uma propriedade de data, ou None."""
    if nome not in ev:
        return None
    params, v = ev[nome][0]
    return ler_data(v, params)


def texto(ev, nome):
    if nome not in ev:
        return ""
    return desescapar(ev[nome][0][1])


def gerar(inicio, regra, fim):
    """Ocorrências (datetime) da RRULE a partir de inicio, até a data fim. COUNT conta desde inicio."""
    freq = regra.get("FREQ")
    n = int(regra.get("INTERVAL", "1"))
    total_max = int(regra["COUNT"]) if "COUNT" in regra else None
    until = None
    if "UNTIL" in regra:
        until = ler_data(regra["UNTIL"], {})[0]
        if "T" not in regra["UNTIL"]:
            until += dt.timedelta(days=1)  # UNTIL em data inclui o dia todo
    byday = {DIAS[d[-2:]] for d in regra["BYDAY"].split(",")} if "BYDAY" in regra else None

    def candidatos():
        if freq == "DAILY":
            k = 0
            while True:
                yield inicio + dt.timedelta(days=k * n)
                k += 1
        elif freq == "WEEKLY":
            segunda = inicio - dt.timedelta(days=inicio.weekday())
            dias = sorted(byday or {inicio.weekday()})
            j = 0
            while True:
                base = segunda + dt.timedelta(weeks=j * n)
                for wd in dias:
                    d = base + dt.timedelta(days=wd)
                    if d >= inicio:
                        yield d
                j += 1
        elif freq == "MONTHLY":
            j = 0
            while True:
                ano, mes = divmod(inicio.year * 12 + inicio.month - 1 + j * n, 12)
                j += 1
                if inicio.day <= monthrange(ano, mes + 1)[1]:
                    d = inicio.replace(year=ano, month=mes + 1)
                    if not byday or d.weekday() in byday:
                        yield d
        elif freq == "YEARLY":
            j = 0
            while True:
                ano = inicio.year + j * n
                j += 1
                try:
                    yield inicio.replace(year=ano)
                except ValueError:  # 29/fev em ano não bissexto
                    continue
        else:
            raise ValueError(f"FREQ não suportada: {freq}")

    feitas = 0
    for d in candidatos():
        if d.date() > fim or (until and d > until):
            break
        feitas += 1
        if total_max and feitas > total_max:
            break
        yield d


def instancias(ev, ini, fim):
    """Lista de (inicio, fim, dia_inteiro) das ocorrências do evento dentro de [ini, fim]."""
    inicio, dia_int = valor(ev, "DTSTART")
    if "DTEND" in ev:
        dur = valor(ev, "DTEND")[0] - inicio
    else:
        dur = dt.timedelta(days=1 if dia_int else 0)
    if dur < dt.timedelta(0):
        dur = dt.timedelta(0)
    regra = {}
    if "RRULE" in ev:
        regra = dict(p.split("=", 1) for p in ev["RRULE"][0][1].split(";") if "=" in p)
    excluidas = set()
    for params, v in ev.get("EXDATE", []):
        for x in v.split(","):
            excluidas.add(ler_data(x.strip(), params)[0])
    starts = gerar(inicio, regra, fim) if regra else [inicio]
    out = []
    for s in starts:
        if s.date() < ini or s in excluidas:
            continue
        if s.date() > fim:
            break
        out.append((s, s + dur, dia_int))
    return out


def somar_meses(d, k):
    ano, mes = divmod(d.year * 12 + d.month - 1 + k, 12)
    return dt.date(ano, mes + 1, 1)


def converter(fontes, hoje):
    """fontes: [(id, nome, cor, texto_ical)]. Janela: -2 a +12 meses a partir de hoje."""
    ini = somar_meses(hoje, -2)
    fim = somar_meses(hoje, 13) - dt.timedelta(days=1)
    eventos = []

    def emitir(aid, ev, s, e, dia_int):
        base = {"agenda": aid, "titulo": texto(ev, "SUMMARY") or "(sem título)", "local": texto(ev, "LOCATION")}
        if dia_int:
            for k in range(max(1, (e - s).days)):
                d = s.date() + dt.timedelta(days=k)
                if ini <= d <= fim:
                    eventos.append({**base, "dia": d.isoformat(), "ini": None, "fim": None})
        else:
            extra = {"fim_dia": e.date().isoformat()} if e.date() != s.date() else {}
            eventos.append({**base, "dia": s.date().isoformat(), "ini": s.strftime("%H:%M"), "fim": e.strftime("%H:%M"), **extra})

    for aid, _nome, _cor, txt in fontes:
        blocos = []
        for ev in eventos_de(txt):
            try:
                valor(ev, "DTSTART")  # evento sem data válida é ignorado
                blocos.append(ev)
            except (ValueError, KeyError, IndexError):
                continue
        mestres = [ev for ev in blocos if "RECURRENCE-ID" not in ev]
        ovs = [ev for ev in blocos if "RECURRENCE-ID" in ev]
        substituidas = {}  # (uid, início original) -> override ou None (cancelada)
        for ov in ovs:
            rec = valor(ov, "RECURRENCE-ID")[0]
            cancelado = texto(ov, "STATUS") == "CANCELLED"
            substituidas[(texto(ov, "UID"), rec)] = None if cancelado else ov
        for m in mestres:
            if texto(m, "STATUS") == "CANCELLED":
                continue
            uid = texto(m, "UID")
            for s, e, di in instancias(m, ini, fim):
                if (uid, s) not in substituidas:
                    emitir(aid, m, s, e, di)
        for ov in ovs:
            if texto(ov, "STATUS") != "CANCELLED":
                for s, e, di in instancias(ov, ini, fim):
                    emitir(aid, ov, s, e, di)

    eventos.sort(key=lambda x: (x["dia"], x["ini"] or "", x["agenda"]))
    return {
        "atualizado": hoje.isoformat(),
        "fuso": FUSO,
        "agendas": [{"id": aid, "nome": nome, "cor": cor} for aid, nome, cor, _ in fontes],
        "eventos": eventos,
    }


# ---------- arquivo e linha de comando ----------

def gravar(caminho, dados):
    pasta = os.path.dirname(os.path.abspath(caminho))
    os.makedirs(pasta, exist_ok=True)
    fd, tmp = tempfile.mkstemp(dir=pasta, suffix=".tmp")
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as f:
            json.dump(dados, f, ensure_ascii=False, indent=1)
        os.replace(tmp, caminho)
    except BaseException:
        if os.path.exists(tmp):
            os.remove(tmp)
        raise


def main(argv=None):
    p = argparse.ArgumentParser()
    p.add_argument("--endereco", default=ENDERECO_PADRAO)
    p.add_argument("--saida", default=SAIDA_PADRAO)
    a = p.parse_args(argv)
    try:
        enderecos = ler_enderecos(a.endereco)
    except (OSError, ValueError) as e:
        print(f"Erro no arquivo de endereços: {e}")
        return 1
    if not enderecos:
        print("Sem endereço em", a.endereco, "- mantendo o eventos.json anterior.")
        return 0
    fontes = []
    for i, (nome, cor, url) in enumerate(enderecos):
        try:
            txt = baixar(url)
        except Exception as e:  # sem imprimir a URL
            print(f"Agenda '{nome}': falha ({type(e).__name__}). Nada foi gravado.")
            return 1
        fontes.append((f"a{i}", nome, cor, txt))
    dados = converter(fontes, dt.datetime.now(SP).date())
    gravar(a.saida, dados)
    print(f"{len(dados['eventos'])} eventos de {len(fontes)} agenda(s) gravados em {a.saida}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
