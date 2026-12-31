"""Testes com dados INVENTADOS para o conversor iCal -> eventos.json."""
import datetime as dt
import os
import tempfile

import sincronizar as s

TEXTO = "\r\n".join([
    "BEGIN:VCALENDAR",
    "BEGIN:VEVENT",
    "UID:semanal-1",
    "DTSTART;TZID=America/Sao_Paulo:20260105T100000",
    "DTEND;TZID=America/Sao_Paulo:20260105T110000",
    "RRULE:FREQ=WEEKLY;BYDAY=MO,WE;COUNT=6",
    "EXDATE;TZID=America/Sao_Paulo:20260112T100000",
    "SUMMARY:Aula de teste",
    "END:VEVENT",
    "BEGIN:VEVENT",
    "UID:viagem-1",
    "DTSTART;VALUE=DATE:20260110",
    "DTEND;VALUE=DATE:20260112",
    "SUMMARY:Viagem inventada",
    "END:VEVENT",
    "BEGIN:VEVENT",
    "UID:ny-1",
    "DTSTART;TZID=America/New_York:20260120T100000",
    "DTEND;TZID=America/New_York:20260120T110000",
    "SUMMARY:Fuso Nova York",
    "END:VEVENT",
    "BEGIN:VEVENT",
    "UID:utc-1",
    "DTSTART:20260201T150000Z",
    "DTEND:20260201T160000Z",
    "SUMMARY:Fuso UTC",
    "END:VEVENT",
    "BEGIN:VEVENT",
    "UID:dobrada-1",
    "DTSTART:20260115T090000",
    "DTEND:20260115T100000",
    "SUMMARY:Reuni",
    " ão\\, equipe\\; ok",
    "LOCATION:Sala 1\\nAndar 2",
    "END:VEVENT",
    "BEGIN:VEVENT",
    "UID:cancelado-1",
    "DTSTART:20260122T090000",
    "DTEND:20260122T100000",
    "STATUS:CANCELLED",
    "SUMMARY:Cancelado de teste",
    "END:VEVENT",
    "BEGIN:VEVENT",
    "UID:hora-1",
    "DTSTART:20260106T090000",
    "DTEND:20260106T100000",
    "RRULE:FREQ=HOURLY",
    "SUMMARY:Por hora inventado",
    "END:VEVENT",
    "END:VCALENDAR",
])

hoje = dt.date(2026, 1, 2)
r = s.converter([("a0", "Teste", "#0A84FF", TEXTO)], hoje)
ev = r["eventos"]


def do(titulo):
    return [x for x in ev if x["titulo"] == titulo]


# semanal: COUNT=6 (5,7,12,14,19,21), 12 excluído por EXDATE
assert [x["dia"] for x in do("Aula de teste")] == ["2026-01-05", "2026-01-07", "2026-01-14", "2026-01-19", "2026-01-21"], do("Aula de teste")
assert do("Aula de teste")[0]["ini"] == "10:00" and do("Aula de teste")[0]["fim"] == "11:00"

# dia inteiro: 10 e 11 (DTEND é exclusivo), sem horário
assert [(x["dia"], x["ini"]) for x in do("Viagem inventada")] == [("2026-01-10", None), ("2026-01-11", None)]

# fuso: 10:00 em Nova York (EST, -5) = 12:00 em São Paulo (-3)
assert do("Fuso Nova York")[0]["ini"] == "12:00" and do("Fuso Nova York")[0]["dia"] == "2026-01-20"
# UTC 15:00 = 12:00 em São Paulo
assert do("Fuso UTC")[0]["ini"] == "12:00" and do("Fuso UTC")[0]["dia"] == "2026-02-01"

# linha dobrada, escapes e local
x = do("Reunião, equipe; ok")[0]
assert x["local"] == "Sala 1\nAndar 2", x

# cancelado não aparece
assert do("Cancelado de teste") == []

# cor e nome da agenda vão junto
assert r["agendas"] == [{"id": "a0", "nome": "Teste", "cor": "#0A84FF"}]

# endereços: formato "Nome | #cor | URL" ou só URL; comentários ignorados
with tempfile.TemporaryDirectory() as d:
    c = os.path.join(d, "endereco.txt")
    with open(c, "w", encoding="utf-8") as f:
        f.write("# comentário\n\nTrabalho | #ff0000 | https://calendar.google.com/x\nhttps://calendar.google.com/y\n")
    e = s.ler_enderecos(c)
    assert e[0] == ("Trabalho", "#ff0000", "https://calendar.google.com/x"), e
    assert e[1][0] == "Agenda 2" and e[1][2].endswith("/y"), e

# FREQ não suportada pula só o evento (os outros continuam: asserts acima já provam)
assert do("Por hora inventado") == []

# mensal com BYDAY: "2MO" = 2ª segunda, "-1FR" = última sexta, independe do dia do DTSTART
def dias_mensal(regra, inicio):
    txt = "\r\n".join(["BEGIN:VCALENDAR", "BEGIN:VEVENT", "UID:m-1", f"DTSTART:{inicio}T090000",
                       f"DTEND:{inicio}T100000", f"RRULE:{regra}", "SUMMARY:Mensal", "END:VEVENT", "END:VCALENDAR"])
    return [x["dia"] for x in s.converter([("a0", "T", "#0A84FF", txt)], dt.date(2026, 1, 2))["eventos"]]

assert dias_mensal("FREQ=MONTHLY;BYDAY=2MO;COUNT=3", "20260112") == ["2026-01-12", "2026-02-09", "2026-03-09"]
assert dias_mensal("FREQ=MONTHLY;BYDAY=-1FR;COUNT=3", "20260130") == ["2026-01-30", "2026-02-27", "2026-03-27"]

# BYSETPOS: última dia útil do mês; BYMONTHDAY: sexta 13 e último dia do mês
assert dias_mensal("FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-1;COUNT=3", "20260130") == ["2026-01-30", "2026-02-27", "2026-03-31"]
assert dias_mensal("FREQ=MONTHLY;BYDAY=FR;BYMONTHDAY=13;COUNT=2", "20260213") == ["2026-02-13", "2026-03-13"]
assert dias_mensal("FREQ=MONTHLY;BYMONTHDAY=-1;COUNT=3", "20260131") == ["2026-01-31", "2026-02-28", "2026-03-31"]

# BYSETPOS fora do mensal pula o evento; semanal com DOMINGO e mensal sem BYDAY continuam iguais
assert dias_mensal("FREQ=WEEKLY;BYDAY=MO;BYSETPOS=1;COUNT=2", "20260105") == []
assert dias_mensal("FREQ=WEEKLY;BYDAY=SU;COUNT=2", "20260104") == ["2026-01-04", "2026-01-11"]
assert dias_mensal("FREQ=MONTHLY;COUNT=2", "20260115") == ["2026-01-15", "2026-02-15"]

# só https em calendar.google.com
for url in ["http://calendar.google.com/x", "https://exemplo.com/x"]:
    try:
        s.baixar(url)
        raise AssertionError("deveria recusar " + url)
    except ValueError:
        pass

print("test_sincronizar: OK")
