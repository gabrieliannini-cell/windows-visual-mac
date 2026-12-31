"""Monitor de desempenho (Windows 11, sem admin, so leitura). Uso: monitor.py [--minutos N | --sair | --teste]"""
import csv, ctypes, os, re, subprocess, sys, time
from collections import deque
from ctypes import wintypes as w
from datetime import datetime

DIR = os.path.dirname(os.path.abspath(__file__))
CSV, MD, PID = (os.path.join(DIR, n) for n in ("dados.csv", "relatorio.md", "monitor.pid"))
STEP, LIMITE, NCPU = 10, 5 * 2**20, os.cpu_count()
KEYS = ["claude", "ajudantes", "visual_mac", "warsaw", "defender", "dwm", "word", "chrome", "outros", "monitor"]
VISUAL_ROOTS = {"seelen-ui.exe", "slu-service.exe", "mac.exe"}
VISUAL_NAMES = ("bolinhas", "somteclas", "brilho")
FIXOS = {"msmpeng.exe": "defender", "nissrv.exe": "defender", "mpdefendercoreservice.exe": "defender",
         "dwm.exe": "dwm", "winword.exe": "word", "chrome.exe": "chrome", "core.exe": "warsaw"}
GPU_RE = re.compile(r"pid_(\d+)_luid_(\w+?)_phys_\d+_eng_(\d+)_engtype_(.*)")
MOTORES = ("3D", "Copy", "VideoDecode", "Compute")
K32, PDH, NT = ctypes.WinDLL("kernel32"), ctypes.WinDLL("pdh"), ctypes.WinDLL("ntdll")
for f in (K32.OpenProcess, K32.CreateMutexW, K32.GetCurrentProcess):
    f.restype = ctypes.c_void_p
K32.SetPriorityClass.argtypes = [ctypes.c_void_p, w.DWORD]
K32.TerminateProcess.argtypes = [ctypes.c_void_p, w.UINT]
K32.GetProcessTimes.argtypes = [ctypes.c_void_p] + [ctypes.c_void_p] * 4
I64 = ctypes.c_int64


class SPI(ctypes.Structure):  # SYSTEM_PROCESS_INFORMATION (inclui processos protegidos)
    _fields_ = [("next", w.ULONG), ("threads", w.ULONG), ("ws_priv", I64), ("hf", w.ULONG), ("thw", w.ULONG),
                ("cycles", ctypes.c_uint64), ("create", I64), ("user", I64), ("kernel", I64),
                ("len", w.USHORT), ("maxlen", w.USHORT), ("name", ctypes.c_void_p), ("pri", w.LONG),
                ("pid", ctypes.c_void_p), ("ppid", ctypes.c_void_p)]


class PDHItem(ctypes.Structure):
    _fields_ = [("name", ctypes.c_wchar_p), ("status", w.DWORD), ("val", ctypes.c_double)]


class MEM(ctypes.Structure):
    _fields_ = [("len", w.DWORD), ("load", w.DWORD)] + [(n, ctypes.c_uint64) for n in
                ("total", "avail", "a", "b", "c", "d", "e")]


def procs_now():
    size = 1 << 20
    while True:
        buf, need = ctypes.create_string_buffer(size), w.ULONG()
        r = NT.NtQuerySystemInformation(5, buf, size, ctypes.byref(need)) & 0xFFFFFFFF
        if r == 0:
            break
        if r != 0xC0000004:
            raise OSError(f"NtQuerySystemInformation 0x{r:08X}")
        size = need.value + 65536
    procs, off = {}, 0
    while True:
        s = SPI.from_buffer(buf, off)
        pid = s.pid or 0
        nome = ctypes.wstring_at(s.name, s.len // 2).lower() if s.name else "idle"
        procs[pid] = {"pid": pid, "ppid": s.ppid or 0, "name": nome, "born": s.create,
                      "t": s.user + s.kernel, "ws": s.ws_priv, "cy": s.cycles}
        if not s.next:
            return procs
        off += s.next


def ancestors(p, procs):
    seen = {p["pid"]}
    while True:
        a = procs.get(p["ppid"])
        # pai mais novo que o filho = PID reutilizado
        if not a or a["pid"] in seen or a["born"] > p["born"]:
            return
        seen.add(a["pid"])
        yield a
        p = a


def classify(p, procs, me):
    anc = list(ancestors(p, procs))
    if p["pid"] == me or any(a["pid"] == me for a in anc):
        return "monitor"
    n, nomes = p["name"], {a["name"] for a in anc}
    if n in VISUAL_ROOTS or n.startswith(VISUAL_NAMES) or (n == "msedgewebview2.exe" and nomes & VISUAL_ROOTS):
        return "visual_mac"
    if n == "claude.exe":
        return "claude"
    if n in FIXOS:
        return FIXOS[n]
    return "ajudantes" if "claude.exe" in nomes else "outros"


def gpu_resumo(itens):
    """Como o Gerenciador de Tarefas: soma por motor fisico, maximo entre motores do mesmo tipo."""
    motor, porpid = {}, {}
    for nome, v in itens:
        m = GPU_RE.match(nome)
        if m:
            k = (m[4], m[2], m[3])
            motor[k] = motor.get(k, 0.0) + v
            porpid[int(m[1])] = porpid.get(int(m[1]), 0.0) + v
    tipos = dict.fromkeys(MOTORES, 0.0)
    for (t, _, _), v in motor.items():
        t = t.split()[0] if t else "?"
        if t in tipos:
            tipos[t] = max(tipos[t], v)
    return tipos, porpid


def media_pico(amostras, chave, agora, janela):
    s = [a for a in amostras if agora - a["ts"] <= janela]
    peso = sum(a["dt"] for a in s)
    if not peso:
        return 0.0, 0.0
    return sum(chave(a) * a["dt"] for a in s) / peso, max(chave(a) for a in s)


def sys_times():
    i, k, u = I64(), I64(), I64()
    K32.GetSystemTimes(ctypes.byref(i), ctypes.byref(k), ctypes.byref(u))
    return i.value, k.value + u.value  # kernel ja inclui idle


def meu_cpu(handle=None):
    c, e, k, u = I64(), I64(), I64(), I64()
    K32.GetProcessTimes(handle or K32.GetCurrentProcess(), *map(ctypes.byref, (c, e, k, u)))
    return (k.value + u.value) / 1e7


class Pdh:
    PATHS = {"gpu": r"\GPU Engine(*)\Utilization Percentage",
             "ded": r"\GPU Adapter Memory(*)\Dedicated Usage",
             "comp": r"\GPU Adapter Memory(*)\Shared Usage",
             "cpu": r"\Processor(_Total)\% Processor Time",
             "dpc": r"\Processor(_Total)\% DPC Time",
             "irq": r"\Processor(_Total)\% Interrupt Time",
             "util": r"\Processor Information(_Total)\% Processor Utility",
             "perf": r"\Processor Information(_Total)\% Processor Performance",
             "freq": r"\Processor Information(_Total)\Processor Frequency",
             "temp": r"\Thermal Zone Information(*)\Temperature"}

    def __init__(self):
        self.q, self.h = ctypes.c_void_p(), {}
        if PDH.PdhOpenQueryW(None, None, ctypes.byref(self.q)):
            raise OSError("PdhOpenQuery")
        for k, path in self.PATHS.items():
            h = ctypes.c_void_p()
            if not PDH.PdhAddEnglishCounterW(self.q, path, None, ctypes.byref(h)):
                self.h[k] = h
        self.collect()

    def collect(self):
        PDH.PdhCollectQueryData(self.q)

    def items(self, k):
        if k not in self.h:
            return []
        bs, n, fmt = w.DWORD(0), w.DWORD(0), 0x200 | 0x8000  # DOUBLE | NOCAP100
        PDH.PdhGetFormattedCounterArrayW(self.h[k], fmt, ctypes.byref(bs), ctypes.byref(n), None)
        buf = ctypes.create_string_buffer(bs.value or 1)
        if PDH.PdhGetFormattedCounterArrayW(self.h[k], fmt, ctypes.byref(bs), ctypes.byref(n), buf):
            return []
        arr = ctypes.cast(buf, ctypes.POINTER(PDHItem))
        return [(arr[i].name, arr[i].val) for i in range(n.value) if arr[i].status in (0, 1)]

    def one(self, k):
        v = self.items(k)
        return v[0][1] if v else 0.0


def dumps_novos(xml, inicio):
    """O WER reenvia eventos de dumps antigos: conta so dumps WATCHDOG datados depois do inicio, sem repetir."""
    corte = datetime.fromtimestamp(inicio).strftime("%Y%m%d-%H%M")
    return {d for d in re.findall(rb"WATCHDOG\w*-(\d{8}-\d{4})\.dmp", xml) if d.decode() >= corte}


def eventos(desde_s):
    """(Display 4101, LiveKernelEvent) desde o inicio do monitor, e o CPU gasto nas consultas."""
    janela = f"TimeCreated[timediff(@SystemTime) <= {int(desde_s * 1000)}]"
    out, custo = [], 0.0
    for log, q in (("System", f"*[System[Provider[@Name='Display'] and EventID=4101 and {janela}]]"),
                   ("Application", f"*[System[Provider[@Name='Windows Error Reporting'] and EventID=1001 and {janela}]]"
                                   " and *[EventData[Data='LiveKernelEvent']]")):
        p = subprocess.Popen(["wevtutil", "qe", log, f"/q:{q}", "/f:xml"], stdout=subprocess.PIPE,
                             stderr=subprocess.PIPE, creationflags=0x08000000 | 0x4000)  # BELOW_NORMAL: em IDLE passava fome
        xml = p.communicate(timeout=30)[0]
        custo += meu_cpu(int(p._handle))
        n = xml.count(b"<Event ") if log == "System" else len(dumps_novos(xml, time.time() - desde_s))
        out.append(n if p.returncode == 0 else "erro")
    return out, custo


def relatorio(am, ev, custo_pct):
    a, now = am[-1], am[-1]["ts"]
    mp = lambda f, j: "{:.1f} / {:.1f}".format(*media_pico(am, f, now, j))
    lin = lambda nome, f, fmt="{:.1f}": f"| {nome} | {fmt.format(f(a))} | {mp(f, 600)} | {mp(f, 3600)} |"
    L = ["# Desempenho do computador", "",
         f"Atualizado em {datetime.now():%d/%m/%Y %H:%M:%S}. Amostra a cada {STEP} s; {len(am)} amostras na última hora "
         f"({(now - am[0]['ts'] + am[0]['dt']) / 60:.1f} min cobertos).", "",
         "| Medida (% da CPU total) | agora | 10 min média/pico | 1 h média/pico |", "|---|---|---|---|",
         lin("**CPU total**", lambda x: x["cpu"])]
    L += [lin(k, lambda x, k=k: x["origem"][k]) for k in KEYS]
    L += [lin("sem dono", lambda x: x["semdono"]), lin("DPC", lambda x: x["dpc"]),
          lin("Interrupções", lambda x: x["irq"]), lin("GetSystemTimes (conferência)", lambda x: x["cpu_gst"]),
          lin("Utility (escala do Gerenciador)", lambda x: x["util"]),
          lin("Clock efetivo (MHz)", lambda x: x["mhz"], "{:.0f}"),
          lin("RAM em uso (GB)", lambda x: x["ram_total"])]
    L += [lin(f"GPU {m} (%)", lambda x, m=m: x["gpu"][m]) for m in MOTORES]
    L += [lin("GPU memória dedicada (MB)", lambda x: x["ded"], "{:.0f}"),
          lin("GPU memória compartilhada (MB)", lambda x: x["comp"], "{:.0f}"),
          "", "## RAM privada por origem agora (MB)", "",
          ", ".join(f"{k} {a['ram'][k]:.0f}" for k in KEYS),
          "", "## Quem mais pesa (média de 10 min)", ""]
    for titulo, campo in (("CPU", "nomes"), ("GPU", "gpunomes")):
        nomes = {n for x in am if now - x["ts"] <= 600 for n in x[campo]}
        top = sorted(((media_pico(am, lambda x: x[campo].get(n, 0.0), now, 600), n) for n in nomes), reverse=True)
        L += [f"### {titulo} por processo (média / pico, %)", ""]
        L += [f"{i}. {n}: {m:.1f} / {p:.1f}" for i, ((m, p), n) in enumerate(top[:5 if titulo == "CPU" else 3], 1)]
        L.append("")
    temp = f"{a['temp']:.0f} °C (zona térmica ACPI, não é o sensor do núcleo)" if a["temp"] else "não disponível"
    L += [f"- Temperatura: {temp}",
          f"- Falhas de vídeo desde o início do monitor: Display 4101 = {ev[0]}, LiveKernelEvent de vídeo (dumps WATCHDOG novos) = {ev[1]}",
          f"- Custo do próprio monitor: {custo_pct:.2f}% da CPU total",
          "- \"sem dono\" = total menos a soma de todos os processos vivos (inclui protegidos). Sobra: processos que "
          "nasceram e morreram entre amostras, interrupções/DPC e a contagem por ticks do Windows."]
    return "\n".join(L) + "\n"


def grava_atomico(path, texto):
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        f.write(texto)
    try:
        os.replace(tmp, path)
    except PermissionError:
        pass  # arquivo aberto por outro programa: tenta no proximo minuto


def grava_csv(a):
    row = {"hora": datetime.now().strftime("%Y-%m-%d %H:%M:%S")}
    row.update({k: round(a[k], 1) for k in ("cpu", "cpu_gst", "semdono", "dpc", "irq", "util", "mhz", "ram_total",
                                            "ded", "comp", "temp")})
    row.update({f"cpu_{k}": round(a["origem"][k], 2) for k in KEYS})
    row.update({f"ram_{k}_MB": round(a["ram"][k]) for k in KEYS})
    row.update({f"gpu_{m}": round(a["gpu"][m], 1) for m in MOTORES})
    for col, campo, n in (("top_cpu", "nomes", 5), ("top_gpu", "gpunomes", 3)):
        row[col] = ";".join(f"{k}={v:.1f}" for k, v in sorted(a[campo].items(), key=lambda x: -x[1])[:n])
    if os.path.exists(CSV) and os.path.getsize(CSV) > LIMITE:
        os.replace(CSV, os.path.join(DIR, "dados.1.csv"))
    novo = not os.path.exists(CSV)
    with open(CSV, "a", newline="", encoding="utf-8") as f:
        cw = csv.DictWriter(f, list(row))
        if novo:
            cw.writeheader()
        cw.writerow(row)


def amostra(pdh, ant, me):
    idle, tot = sys_times()
    procs = procs_now()
    pdh.collect()
    if not ant:
        return None, (idle, tot, procs, time.time())
    d_idle, d_tot, pp = idle - ant[0], tot - ant[1], ant[2]
    origem, ram = dict.fromkeys(KEYS, 0.0), dict.fromkeys(KEYS, 0.0)
    nomes = {}
    for pid, p in procs.items():
        if pid == 0:
            continue
        k = classify(p, procs, me)
        old = pp.get(pid)
        # processo novo: o tempo acumulado dele ocorreu no intervalo
        dt = p["t"] - old["t"] if old and old["born"] == p["born"] else p["t"]
        pct = 100.0 * max(0, dt) / d_tot
        origem[k] += pct
        ram[k] += p["ws"] / 2**20
        nomes[p["name"]] = nomes.get(p["name"], 0.0) + pct
    gpu, porpid = gpu_resumo(pdh.items("gpu"))
    gpunomes = {}
    for pid, v in porpid.items():
        n = procs[pid]["name"] if pid in procs else f"pid {pid} (encerrado)"
        gpunomes[n] = gpunomes.get(n, 0.0) + v
    mem = MEM(len=ctypes.sizeof(MEM))
    K32.GlobalMemoryStatusEx(ctypes.byref(mem))
    temps = [v - 273.15 for _, v in pdh.items("temp") if v > 273.15]
    cpu = pdh.one("cpu")
    a = {"ts": time.time(), "dt": time.time() - ant[3], "cpu": cpu, "cpu_gst": 100.0 * (d_tot - d_idle) / d_tot,
         "origem": origem, "ram": ram, "semdono": cpu - sum(origem.values()), "dpc": pdh.one("dpc"),
         "irq": pdh.one("irq"), "util": pdh.one("util"), "mhz": pdh.one("freq") * pdh.one("perf") / 100,
         "ram_total": (mem.total - mem.avail) / 2**30, "gpu": gpu, "temp": max(temps, default=0.0),
         "ded": sum(v for _, v in pdh.items("ded")) / 2**20, "comp": sum(v for _, v in pdh.items("comp")) / 2**20,
         "nomes": {n: v for n, v in nomes.items() if v >= 0.05},
         "gpunomes": {n: v for n, v in gpunomes.items() if v >= 0.05}}
    return a, (idle, tot, procs, a["ts"])


def rodar(minutos):
    mutex = K32.CreateMutexW(None, False, "Local\\MonitorDesempenhoPy")  # vivo ate o processo sair
    if not mutex or K32.GetLastError() == 183:
        print("monitor ja esta rodando")
        return
    K32.SetPriorityClass(K32.GetCurrentProcess(), 0x40)  # IDLE, so o proprio monitor
    grava_atomico(PID, str(os.getpid()))
    pdh, am, ant, aquec = Pdh(), deque(), None, True
    inicio, ult, ev, filhos = time.time(), 0.0, [0, 0], 0.0
    cpu0 = meu_cpu()
    while not minutos or time.time() - inicio < minutos * 60:
        t0 = time.time()
        try:
            a, ant = amostra(pdh, ant, os.getpid())
            if a and aquec:
                aquec = False  # 1a amostra distorcida pela partida em prioridade IDLE
            elif a:
                am.append(a)
                while a["ts"] - am[0]["ts"] > 3600:
                    am.popleft()
                grava_csv(a)
                if a["ts"] - ult >= 60:
                    ult = a["ts"]
                    ev, c = eventos(a["ts"] - inicio)
                    filhos += c
                    custo = 100 * (meu_cpu() - cpu0 + filhos) / (time.time() - inicio) / NCPU
                    grava_atomico(MD, relatorio(am, ev, custo))
        except Exception as e:
            with open(os.path.join(DIR, "erros.log"), "w", encoding="utf-8") as f:  # so o ultimo erro
                f.write(f"{datetime.now()} {e!r}\n")
        time.sleep(max(0, STEP - (time.time() - t0)))
    if am:
        custo = 100 * (meu_cpu() - cpu0 + filhos) / (time.time() - inicio) / NCPU
        grava_atomico(MD, relatorio(am, ev, custo))
    os.remove(PID)


def sair():
    try:
        pid = int(open(PID, encoding="utf-8").read())
    except (OSError, ValueError):
        return print("nao ha PID gravado")
    cmd = subprocess.run(["powershell", "-NoProfile", "-Command",
                          f"(Get-CimInstance Win32_Process -Filter 'ProcessId={pid}').CommandLine"],
                         capture_output=True, text=True, creationflags=0x08000000).stdout
    if os.path.abspath(__file__).lower() not in cmd.lower():
        return print(f"PID {pid} nao e este monitor; nada encerrado")
    h = K32.OpenProcess(1, False, pid)
    print(f"monitor {pid} encerrado" if h and K32.TerminateProcess(h, 0) else f"falha ao encerrar {pid}")
    os.remove(PID)


def teste():
    P = lambda pid, ppid, name, born=None: {"pid": pid, "ppid": ppid, "name": name, "born": born or pid}
    procs = {p["pid"]: p for p in [P(1, 0, "claude.exe"), P(2, 1, "bash.exe"), P(3, 2, "python.exe"),
             P(4, 0, "seelen-ui.exe"), P(5, 4, "msedgewebview2.exe"), P(6, 0, "chrome.exe"),
             P(7, 0, "bolinhas.exe"), P(8, 1, "claude.exe"), P(9, 0, "node.exe"), P(10, 0, "msedgewebview2.exe"),
             P(11, 0, "core.exe"), P(12, 1, "node.exe", born=0.5), P(13, 3, "pythonw.exe")]}
    esperado = {1: "claude", 2: "ajudantes", 3: "ajudantes", 5: "visual_mac", 6: "chrome", 7: "visual_mac",
                8: "claude", 9: "outros", 10: "outros", 11: "warsaw", 12: "outros", 13: "monitor"}
    for pid, k in esperado.items():
        assert classify(procs[pid], procs, 13) == k, (pid, k)
    am = [{"ts": 0, "dt": 10, "v": 90}, {"ts": 1000, "dt": 10, "v": 10}, {"ts": 1020, "dt": 30, "v": 50}]
    assert media_pico(am, lambda a: a["v"], 1020, 600) == (40.0, 50)
    assert media_pico(am, lambda a: a["v"], 1020, 3600) == (50.0, 90)
    t, pp = gpu_resumo([("pid_1_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 20), ("pid_2_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 30),
                        ("pid_2_luid_0x0_0x1_phys_0_eng_1_engtype_3D", 5), ("pid_2_luid_0x0_0x1_phys_0_eng_2_engtype_Compute 0", 7)])
    assert t["3D"] == 50 and t["Compute"] == 7 and pp == {1: 20, 2: 42}
    assert os.getpid() in procs_now()
    xml = rb"WATCHDOG-20261224-0015.dmp WATCHDOG4400-20261224-0015.dmp WATCHDOG-20261205-1707.dmp"
    assert len(dumps_novos(xml, datetime(2026, 12, 24, 0, 14).timestamp())) == 1
    print("teste ok")


if __name__ == "__main__":
    if "--teste" in sys.argv:
        teste()
    elif "--sair" in sys.argv:
        sair()
    else:
        rodar(float(sys.argv[sys.argv.index("--minutos") + 1]) if "--minutos" in sys.argv else 0)
