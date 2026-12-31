"""Sons do sistema no estilo do Mac, sintetizados aqui (nada da Apple). sons_mac.py aplica; --desfazer volta."""
import json, os, shutil, subprocess, sys, wave, numpy as np
from pathlib import Path
if os.name == "nt": import winreg as R
SR=44100
def tom(f,dur,queda,parc=((1,1),(2.76,.25),(5.4,.08)),ini=0.0,desliza=0):
    n=int((ini+dur)*SR); t=np.maximum(np.arange(n)/SR-ini,0); y=sum(a*np.sin(2*np.pi*f*k*(t+desliza*t*t/2))*np.exp(-t*queda*(1+.6*(k-1))) for k,a in parc)
    return y*(np.arange(n)>=ini*SR)*np.clip(t/.004,0,1)
def mix(*v):
    n=max(map(len,v)); y=sum(np.pad(x,(0,n-len(x))) for x in v); y*=np.clip((n-np.arange(n))/(SR*.03),0,1); return y/np.abs(y).max()
S={"vidro":(mix(tom(1318.5,1.3,4.5),tom(2637,1.0,7,((1,.35),(2.4,.1)))),.42),
 "gota":(mix(tom(620,.28,16,((1,1),(2,.15)),desliza=2.2)),.45),
 "grave":(mix(tom(196,.45,9,((1,1),(2,.5),(3,.2))),tom(147,.45,9,((1,.7),(2,.3)))),.5),
 "aviso":(mix(tom(880,.9,5),tom(1318.5,1.0,5,ini=.11)),.4),
 "mensagem":(mix(tom(1046.5,.7,7),tom(1568,.8,6,ini=.09),tom(2093,.8,6,ini=.18)),.36),
 "liga":(mix(tom(587,.35,10,((1,1),(2,.2))),tom(880,.45,9,((1,1),(2,.2)),ini=.09)),.4),
 "desliga":(mix(tom(880,.35,10,((1,1),(2,.2))),tom(587,.45,9,((1,1),(2,.2)),ini=.09)),.4),
 "entrada":(mix(*[tom(f,2.6,1.7,((1,1),(2,.4),(3,.18),(4,.08))) for f in (185,277.2,370,466.2,740)]),.45)}
def linux():
    """Tema de sons freedesktop aplicado com gsettings (GNOME). Devolve o código de saída."""
    dados = Path(os.environ.get("XDG_DATA_HOME") or Path.home()/".local"/"share")
    tema = dados/"sounds"/"VisualMac"; estereo = tema/"stereo"; bk = dados/"visual-mac"/"sons-antes.json"
    evs = {"bell":"gota","dialog-information":"vidro","dialog-warning":"gota","dialog-error":"grave",
           "message-new-instant":"mensagem","message-new-email":"aviso","device-added":"liga","device-removed":"desliga",
           "battery-low":"aviso","battery-caution":"aviso","complete":"vidro","desktop-login":"entrada"}
    def gs(*a): return subprocess.run(["gsettings", *a], capture_output=True, text=True, check=True).stdout.strip()
    if "--desfazer" in sys.argv:
        if not bk.exists(): print("sem sons-antes.json; nada a desfazer"); return 0
        for chave, valor in json.loads(bk.read_text()).items(): gs("set", "org.gnome.desktop.sound", chave, valor)
        shutil.rmtree(tema, ignore_errors=True); bk.unlink(); print("sons restaurados"); return 0
    if not bk.exists():
        bk.parent.mkdir(parents=True, exist_ok=True)
        bk.write_text(json.dumps({c: gs("get", "org.gnome.desktop.sound", c) for c in ("theme-name", "event-sounds")}))
    estereo.mkdir(parents=True, exist_ok=True)
    (tema/"index.theme").write_text("[Sound Theme]\nName=VisualMac\nInherits=freedesktop\nDirectories=stereo\n\n[stereo]\nOutputProfile=stereo\n")
    for ev, som in evs.items():
        y, vol = S[som]; x = (y*vol*32767).astype("<i2")
        with wave.open(str(estereo/f"{ev}.wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(x.tobytes())
    gs("set", "org.gnome.desktop.sound", "theme-name", "VisualMac"); gs("set", "org.gnome.desktop.sound", "event-sounds", "true")
    print("sons:", gs("get", "org.gnome.desktop.sound", "theme-name"), gs("get", "org.gnome.desktop.sound", "event-sounds"))
    return 0
if os.name != "nt": sys.exit(linux())
D=Path.home()/"SonsMac"; D.mkdir(exist_ok=True); BK=D/"antes.json"
M={".Default":"gota",'SystemAsterisk':"vidro",'SystemExclamation':"gota",'SystemHand':"grave",'SystemNotification':"vidro",'CriticalBatteryAlarm':"grave",'LowBatteryAlarm':"aviso",'DeviceConnect':"liga",'DeviceDisconnect':"desliga",'DeviceFail':"grave",
 'MailBeep':"aviso",'MessageNudge':"mensagem",'Notification.Default':"vidro",'Notification.IM':"mensagem",'Notification.Mail':"aviso",'Notification.Reminder':"aviso",'Notification.SMS':"mensagem",'Notification.Proximity':"liga",'ProximityConnection':"liga",'FaxBeep':"aviso",'WindowsUAC':"gota",'WindowsUnlock':"liga",'WindowsLogon':"entrada"}
B=r"AppEvents\Schemes"; ch=lambda e:rf"{B}\Apps\.Default\{e}\.Current"
def ler(c):
    try: return R.QueryValue(R.HKEY_CURRENT_USER,c)
    except OSError: return None
if not BK.exists(): BK.write_text(json.dumps({"esquema":ler(B),**{e:ler(ch(e)) for e in M}}))
if "--desfazer" in sys.argv: v=json.loads(BK.read_text()); esq=v.pop("esquema")
else:
    for n,(y,vol) in S.items():
        x=(y*vol*32767).astype("<i2")
        with wave.open(str(D/f"{n}.wav"),"wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(x.tobytes())
        assert abs(x).max()<17000 and len(x)>SR*.2, n
    v={e:str(D/f"{n}.wav") for e,n in M.items()}; esq="MacVisual"; R.SetValue(R.HKEY_CURRENT_USER,rf"{B}\Names\MacVisual",R.REG_SZ,"Mac")
for e,x in v.items():
    if x is not None: R.SetValue(R.HKEY_CURRENT_USER,ch(e),R.REG_SZ,x)
R.SetValue(R.HKEY_CURRENT_USER,B,R.REG_SZ,esq or ".Default"); print("sons:",ler(B),"| conferidos",sum(ler(ch(e))==x for e,x in v.items()),"de",len(v))
