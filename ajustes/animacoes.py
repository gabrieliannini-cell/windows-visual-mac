"""Liga (ou --desfazer desliga) as animacoes do Windows."""
import ctypes as c, sys
u=c.WinDLL("user32",use_last_error=True); u.SystemParametersInfoW.argtypes=[c.c_uint,c.c_uint,c.c_void_p,c.c_uint]
v=0 if "--desfazer" in sys.argv else 1
class A(c.Structure): _fields_=[("cb",c.c_uint),("m",c.c_int)]
a=A(8,v)
r=[u.SystemParametersInfoW(0x49,8,c.byref(a),3),u.SystemParametersInfoW(0x1043,0,c.c_void_p(v),3)]
b=A(8,0); u.SystemParametersInfoW(0x48,8,c.byref(b),0); x=c.c_int(); u.SystemParametersInfoW(0x1042,0,c.byref(x),0)
print("chamadas",r,"| minimizar/restaurar:",b.m,"| efeitos:",x.value)
