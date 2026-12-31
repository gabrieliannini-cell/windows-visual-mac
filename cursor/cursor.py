"""Cursor do Mac (apple_cursor v2.0.1, GPL-3.0). cursor.py aplica; cursor.py --desfazer volta ao anterior."""
import ctypes, json, shutil, sys, winreg as R
from pathlib import Path
A=Path(__file__).parent; D=Path.home()/"CursorMac"
# backup: acha o antigo da pasta do projeto primeiro; se não houver, cria em ~\CursorMac (sobrevive a trocar o ZIP)
BK=next((p for p in (A/"antes/cursor.json", D/"antes/cursor.json") if p.exists()), D/"antes/cursor.json")
M={"Arrow":"Pointer.cur","Help":"Help.cur","AppStarting":"Work.ani","Wait":"Busy.ani","Crosshair":"Cross.cur","IBeam":"Text.cur","NWPen":"Handwriting.cur","No":"Unavailiable.cur","SizeNS":"Vert.cur","SizeWE":"Horz.cur","SizeNWSE":"Dng1.cur","SizeNESW":"Dng2.cur","SizeAll":"Move.cur","UpArrow":"Alternate.cur","Hand":"Link.cur","Pin":"Pin.cur","Person":"Person.cur"}
k=R.OpenKey(R.HKEY_CURRENT_USER,r"Control Panel\Cursors",0,R.KEY_READ|R.KEY_WRITE)
def ler(n):
    try: return R.QueryValueEx(k,n)[0]
    except OSError: return ""
BK.parent.mkdir(parents=True, exist_ok=True)
if not BK.exists(): BK.write_text(json.dumps({n:ler(n) for n in ["",*M]}))
if "--desfazer" in sys.argv: v=json.loads(BK.read_text())
else:
    D.mkdir(exist_ok=True); o=A/"cursor_baixado/x/macOS-Regular-Windows"
    for f in set(M.values()): assert (o/f).read_bytes()[:4] in (b"\0\0\2\0",b"RIFF"),f; shutil.copy2(o/f,D)
    v={"":"Mac",**{n:str(D/f) for n,f in M.items()}}
for n,x in v.items(): R.SetValueEx(k,n,0,R.REG_EXPAND_SZ,x)
R.CloseKey(k)
U=ctypes.WinDLL("user32",use_last_error=True); U.SystemParametersInfoW.argtypes=[ctypes.c_uint,ctypes.c_uint,ctypes.c_void_p,ctypes.c_uint]
r=U.SystemParametersInfoW(0x57,0,None,0); print("aplicado" if r else f"falhou, erro {ctypes.get_last_error()}")
class CI(ctypes.Structure): _fields_=[("cb",ctypes.c_uint),("f",ctypes.c_uint),("h",ctypes.c_void_p),("x",ctypes.c_long),("y",ctypes.c_long)]
c=CI(); c.cb=ctypes.sizeof(CI); U.GetCursorInfo(ctypes.byref(c)); print("cursor visivel:",c.f,"posicao",c.x,c.y)
