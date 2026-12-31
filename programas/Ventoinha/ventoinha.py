"""Controla a ventoinha pelo driver da Lenovo (funcao "limpeza de poeira").
O driver so tem dois modos: maximo e automatico (quem decide e o notebook).
Regras (decide a cada 5 s, com o uso medio dos ultimos 9 s):
  CPU a 60 graus ou mais ......... maximo, ate baixar de 55 (qualquer uso)
  uso acima de 70% ............... maximo
  uso de 40% a 70% ............... "50%": 9 s no maximo, 9 s no automatico
  uso abaixo de 40% .............. automatico
A temperatura vem do log do ThrottleStop (caixa "Log File" marcada),
que so e gravado a cada 60 s. Sem ela,
clock alto (turbo) conta como quente.
Com o arquivo SEMPRE-MAXIMO.txt nesta pasta, fica sempre no maximo.
Com a tampa fechada ou o Windows suspendendo/hibernando, solta a ventoinha na hora.
Com "verificar" (so leitura), diz se o driver responde neste notebook, sem mexer na ventoinha.
Protocolo: github.com/jiarandiana0307/Lenovo-Fan-Control (MIT)."""
import contextlib, ctypes, glob, io, os, sys, threading, time, winreg
from collections import deque
from ctypes import wintypes as w
k = ctypes.WinDLL("kernel32", use_last_error=True)
k.CreateFileW.restype = w.HANDLE
k.CreateFileW.argtypes = [w.LPCWSTR, w.DWORD, w.DWORD, w.LPVOID, w.DWORD, w.DWORD, w.HANDLE]
k.DeviceIoControl.argtypes = [w.HANDLE, w.DWORD, w.LPVOID, w.DWORD, w.LPVOID, w.DWORD, ctypes.POINTER(w.DWORD), w.LPVOID]
k.CloseHandle.argtypes = [w.HANDLE]
k.CreateMutexW.restype = w.HANDLE
k.CreateMutexW.argtypes = [w.LPVOID, w.BOOL, w.LPCWSTR]
pdh = ctypes.WinDLL("pdh")
pdh.PdhOpenQueryW.argtypes = [w.LPCWSTR, w.LPVOID, ctypes.POINTER(w.HANDLE)]
pdh.PdhAddEnglishCounterW.argtypes = [w.HANDLE, w.LPCWSTR, w.LPVOID, ctypes.POINTER(w.HANDLE)]
pdh.PdhCollectQueryData.argtypes = [w.HANDLE]
class FmtValor(ctypes.Structure):
    _fields_ = [("CStatus", w.DWORD), ("valor", ctypes.c_double)]
pdh.PdhGetFormattedCounterValue.argtypes = [w.HANDLE, w.DWORD, ctypes.POINTER(w.DWORD), ctypes.POINTER(FmtValor)]

TEMP_LIGA, TEMP_SOLTA = 60, 55  # graus
DECIDE_S = 5                    # segundos entre decisoes
USO_MEIO, USO_MAX = 40, 70      # % de uso do processador
CLOCK_QUENTE = 130  # % do clock base; so e usado quando nao ha temperatura
LOGS_TS = os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\WinGet\Packages\TechPowerUp.ThrottleStop_Microsoft.Winget.Source_8wekyb3d8bbwe\Logs\*.txt")
NOME = "VentoinhaTurbo"
CLOCK = r"\Processor Information(_Total)\% Processor Performance"
USO = r"\Processor Information(_Total)\% Processor Time"
LOG = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ventoinha.log")
FIXO = os.path.join(os.path.dirname(LOG), "SEMPRE-MAXIMO.txt")  # se este arquivo existir, fica sempre no maximo

def _io(acesso, codigo, entrada, saida=0):
    h = k.CreateFileW(r"\\.\EnergyDrv", acesso, 0, None, 3, 0x80, None)
    if h in (None, w.HANDLE(-1).value): raise ctypes.WinError(ctypes.get_last_error())
    try:
        a = (w.DWORD * len(entrada))(*entrada); b = (w.DWORD * 1)(); n = w.DWORD()
        if not k.DeviceIoControl(h, codigo, a, ctypes.sizeof(a), b if saida else None, 4 if saida else 0, ctypes.byref(n), None):
            raise ctypes.WinError(ctypes.get_last_error())
        return b[0]
    finally: k.CloseHandle(h)
def maximo(ligar): _io(0x40000000, 0x831020C0, [6, 1, int(ligar)])
def estado(): return _io(0x80000000, 0x831020C4, [14], 1)

def abrir_contadores(*nomes):
    q = w.HANDLE()
    if pdh.PdhOpenQueryW(None, None, ctypes.byref(q)): raise OSError("PDH: falha ao abrir")
    cs = []
    for nome in nomes:
        c = w.HANDLE()
        if pdh.PdhAddEnglishCounterW(q, nome, None, ctypes.byref(c)): raise OSError("PDH: falha em " + nome)
        cs.append(c)
    pdh.PdhCollectQueryData(q)
    return q, cs

def ler(q, cs):
    pdh.PdhCollectQueryData(q)
    saida = []
    for c in cs:
        v = FmtValor()
        ruim = pdh.PdhGetFormattedCounterValue(c, 0x200, None, ctypes.byref(v)) or v.CStatus > 1  # PDH_FMT_DOUBLE
        saida.append(0 if ruim else v.valor)
    return saida

def extrair_temp(texto):
    """Ultima temperatura do log do ThrottleStop, achando a coluna pelo cabecalho."""
    col = temp = None
    for linha in texto.splitlines():
        t = linha.split()
        if "TEMP" in t and col is None: col = t.index("TEMP")  # depois do cabecalho, TEMP no fim da linha e aviso de calor
        elif col is not None and len(t) > col + 1:  # +1: ignora linha cortada no meio
            try: v = float(t[col])
            except ValueError: continue
            if 1 <= v <= 115: temp = v
    return temp

def ler_temp():
    """Temperatura atual, ou None se o log nao existe ou esta parado."""
    try:
        arq = max(glob.glob(LOGS_TS), key=os.path.getmtime, default=None)
        if not arq or time.time() - os.path.getmtime(arq) > 90: return None  # o ThrottleStop grava a cada 60 s
        with open(arq, "rb") as f:
            inicio = f.read(4096)
            f.seek(max(4096, os.path.getsize(arq) - 4096))
            return extrair_temp((inicio + b"\n" + f.read()).decode("latin-1"))
    except OSError: return None

def decidir(temp, uso, clock, quente):
    """Devolve (modo, quente); modo e 'maximo', 'meio' ou 'auto'."""
    if temp is None: quente = clock >= CLOCK_QUENTE
    else: quente = temp >= (TEMP_SOLTA if quente else TEMP_LIGA)
    if quente or uso > USO_MAX: return "maximo", quente
    return ("meio" if uso >= USO_MEIO else "auto"), quente

def log(msg):
    try:
        with open(LOG, "a", encoding="utf-8") as f: f.write(time.strftime("%H:%M:%S ") + msg + "\n")
    except OSError: pass

trava = threading.Lock()  # o aviso do Windows chega em outra thread
parado = {"tampa": False, "suspenso": False}
TAMPA = bytes.fromhex("4d0f3eba17b89440a2d1d56379e6a0f3")  # GUID_LIDSWITCH_STATE_CHANGE

def aviso_energia(tipo, guid=b"", valor=1):
    """Trata um aviso de energia do Windows. Devolve True se a ventoinha deve parar."""
    if tipo == 4: parado["suspenso"] = True                      # PBT_APMSUSPEND
    elif tipo == 7: parado.update(tampa=False, suspenso=False)  # voltou pelo usuario: quem abriu esta usando
    elif tipo == 0x12: parado["suspenso"] = False               # resume automatico: a tampa so muda pelo aviso dela
    elif tipo == 0x8013 and guid == TAMPA: parado["tampa"] = valor == 0  # PBT_POWERSETTINGCHANGE
    return any(parado.values())

def pedir(ligar, forcar=False):
    """Liga, renova ou solta. Com a tampa fechada nunca liga. Devolve se ficou ligada."""
    with trava:
        ligar = ligar and not any(parado.values())
        if ligar and forcar: renovar()
        else: maximo(ligar)
        return ligar

@ctypes.WINFUNCTYPE(w.ULONG, w.LPVOID, w.ULONG, w.LPVOID)
def _aviso(_ctx, tipo, dados):
    try:
        guid, valor = b"", 1
        if tipo == 0x8013 and dados: guid, valor = ctypes.string_at(dados, 16), ctypes.string_at(dados + 20, 1)[0]
        antes = any(parado.values())
        if aviso_energia(tipo, guid, valor) and not antes:
            pedir(False); log("tampa fechada ou suspendendo: ventoinha solta")
        elif antes and not any(parado.values()): log("de volta")
    except Exception as e: log(f"erro no aviso de energia: {e}")
    return 0

class Assinatura(ctypes.Structure):
    _fields_ = [("funcao", ctypes.c_void_p), ("ctx", ctypes.c_void_p)]
_assinatura = Assinatura(ctypes.cast(_aviso, ctypes.c_void_p), None)

def assinar_energia():
    p = ctypes.WinDLL("powrprof"); h = ctypes.c_void_p(); ref = ctypes.byref
    p.PowerSettingRegisterNotification.argtypes = [w.LPVOID, w.DWORD, w.LPVOID, w.LPVOID]
    p.PowerRegisterSuspendResumeNotification.argtypes = [w.DWORD, w.LPVOID, w.LPVOID]
    r1 = p.PowerSettingRegisterNotification(TAMPA, 2, ref(_assinatura), ref(h))  # 2 = DEVICE_NOTIFY_CALLBACK
    r2 = p.PowerRegisterSuspendResumeNotification(2, ref(_assinatura), ref(h))
    if r1 or r2: log(f"sem aviso de energia (erros {r1} e {r2})")
    return not (r1 or r2)

def _valor(chave, nome):
    try: return str(winreg.QueryValueEx(chave, nome)[0])
    except OSError: return "?"

def verificar(ler=estado):
    """So le: diz se o driver responde. Nunca liga a ventoinha."""
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r"HARDWARE\DESCRIPTION\System\BIOS") as c:
        fab, modelo, versao = [_valor(c, n) for n in ("SystemManufacturer", "SystemProductName", "SystemVersion")]
    print(f"Notebook: {fab} {modelo} ({versao})")
    try: ler()
    except OSError as e:
        if getattr(e, "winerror", None) == 2:
            print("Driver EnergyDrv não encontrado: este programa não funciona neste notebook.")
            if "thinkpad" in versao.lower(): print("ThinkPads costumam controlar a ventoinha por outro caminho; veja docs/calor.md.")
        else: print("O driver existe, mas recusou a leitura:", e)
        return 1
    print("Driver encontrado e respondeu. Isso ainda não garante a ventoinha: rode 'ventoinha.py teste' e ouça se ela acelera.")
    return 0

def renovar():  # driver para sozinho em ~9 s: reabre o modo maximo
    maximo(False); maximo(True)  # sem espera: quanto menor a pausa, menor o pulso

def main():
    ctypes.set_last_error(0)
    k.CreateMutexW(None, False, NOME)
    if ctypes.get_last_error() == 183: return  # ERROR_ALREADY_EXISTS: ja tem uma instancia
    open(LOG, "w").close()
    assinar_energia()
    q, cs = abrir_contadores(USO, CLOCK)
    ligada = quente = False
    modo, anterior, n, ligou = "auto", None, 0, 0
    usos, clocks = deque(maxlen=9), deque(maxlen=9)  # ultimos ~9 s
    try:
        while True:
            try:
                time.sleep(0.998)
                n += 1
                u, c = ler(q, cs); usos.append(u); clocks.append(c)
                if n % DECIDE_S == 0:
                    temp, uso, clock = ler_temp(), sum(usos) / len(usos), max(clocks)
                    modo, quente = decidir(temp, uso, clock, quente)
                    if os.path.exists(FIXO): modo = "maximo"
                    if (modo, temp is None) != anterior:
                        anterior = (modo, temp is None)
                        log(f"{modo} (temp {'sem leitura' if temp is None else f'{temp:.0f}'}, uso {uso:.0f}%, clock {clock:.0f}%)")
                nova = modo == "maximo" or (modo == "meio" and n // 9 % 2 == 0)
                nova = nova and not any(parado.values())
                if nova and ligada and time.monotonic() - ligou >= 7.5:
                    ligada = pedir(True, True); ligou = time.monotonic()
                elif nova != ligada:
                    ligada = pedir(nova); ligou = time.monotonic()
            except Exception as e:
                log(f"erro no driver: {e}; nova tentativa em 60 s")
                ligada = quente = False
                modo, anterior = "auto", None
                try: maximo(False)
                except Exception: pass
                time.sleep(60)
    finally:
        try: maximo(False)
        except Exception: pass

def autoteste():
    assert decidir(61, 5, 0, False) == ("maximo", True)     # quente liga, mesmo sem uso
    assert decidir(57, 5, 0, True) == ("maximo", True)      # segura ate baixar de 55
    assert decidir(54, 5, 0, True) == ("auto", False)
    assert decidir(57, 5, 200, False) == ("auto", False)    # com temperatura, clock nao conta
    assert decidir(50, 71, 0, False) == ("maximo", False)
    assert decidir(50, 40, 0, False) == ("meio", False)
    assert decidir(50, 70, 0, False) == ("meio", False)
    assert decidir(50, 39, 0, False) == ("auto", False)
    assert decidir(None, 5, 140, False) == ("maximo", True) # sem temperatura: clock decide
    assert decidir(None, 5, 100, True) == ("auto", False)
    log_ts = "DATE TIME MULTI C0% CKMOD BAT_mW TEMP VID POWER\n2026-12-24 17:00:00 35.0 20.1 100.0 0 63 0.9 15.0\nlixo"
    assert extrair_temp(log_ts) == 63 and extrair_temp("") is None
    assert extrair_temp(log_ts.replace("lixo", "2026-12-24 17:00:01 35.0 20.1 100.0 0 97 0.9 15.0 TEMP\n2026-12-24 17:00:02 35.0 20.1 100.0 0 98 0.9 15.0")) == 98
    assert extrair_temp(log_ts[:log_ts.index("63") + 1]) is None  # linha cortada nao vira 6 graus
    assert aviso_energia(0x8013, TAMPA, 0) and not aviso_energia(0x8013, TAMPA, 1)  # tampa fecha e abre
    assert not aviso_energia(0x8013, b"outro", 0)
    assert aviso_energia(4) and not aviso_energia(0x12)  # suspende e volta: 0x12 so solta o suspenso
    assert aviso_energia(0x8013, TAMPA, 0) and aviso_energia(0x12) and not aviso_energia(0x8013, TAMPA, 1)  # 0x12 nao abre a tampa
    global maximo; de_verdade, pedidos = maximo, []; maximo = pedidos.append
    try:
        aviso_energia(4); assert not pedir(True) and not pedir(True, True) and pedidos == [False, False]  # nunca liga fechada
        aviso_energia(7); assert pedir(True) and pedidos[-1] is True
    finally: maximo = de_verdade
    assert assinar_energia()
    def falha(n):
        e = OSError(n, "teste"); e.winerror = n; raise e
    with contextlib.redirect_stdout(io.StringIO()) as out:
        assert verificar(lambda: 0) == 0
        assert verificar(lambda: falha(2)) == 1 and "não encontrado" in out.getvalue()
        assert verificar(lambda: falha(5)) == 1 and "recusou" in out.getvalue()
    print("autoteste OK")

if __name__ == "__main__":
    a = sys.argv[1:]
    if a == ["teste"]:
        print("estado normal:", hex(estado()))
        try:
            maximo(True); time.sleep(1); print("ligada:", hex(estado())); time.sleep(7)
        finally: maximo(False)
        time.sleep(.3); print("de volta:", hex(estado()))
    elif a == ["autoteste"]: autoteste(); sys.stdout.flush(); os._exit(0)  # sem isto, o aviso de energia chega com o Python fechando e derruba a saida
    elif a == ["verificar"]: sys.exit(verificar())
    elif a: print("uso: ventoinha.py [verificar | teste | autoteste]", file=sys.stderr); sys.exit(2)
    else: main()
