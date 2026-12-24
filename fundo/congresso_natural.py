"""Fundo sem vai-e-volta: predio parado, agua e bandeiras sempre para a frente, nuvens em deriva continua. Laco de 27 s."""
import subprocess as sp, numpy as np, os, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
def desloca(q,d,**_):                               # deslocamento bilinear (dy,dx), repetindo a borda
    q=q.astype(np.float32)
    for e in (0,1):
        x=np.clip(np.arange(q.shape[e])-d[e],0,q.shape[e]-1.001); i=x.astype(int); f=(x-i).astype(np.float32).reshape((-1,1,1) if e==0 else (1,-1,1))
        q=q.take(i,e)*(1-f)+q.take(i+1,e)*f
    return q.astype(np.uint8)
os.chdir(Path(__file__).parent/"congresso"); IDLE=0x40; W,H=1920,1080; FPS=24
N,F=216,45; T=3*N; AMP=60.0; Y0=600          # agua: laco de 9 s com fusao de 1,9 s; nuvens: laco de 27 s
def quadros():
    p=sp.Popen(["ffmpeg","-v","error","-threads","2","-i","est.mp4","-frames:v",str(N+F),"-f","rawvideo","-pix_fmt","rgb24","-"],stdout=sp.PIPE,creationflags=IDLE)
    while len(b:=p.stdout.read(W*H*3))==W*H*3: yield np.frombuffer(b,np.uint8).reshape(H,W,3)
def desvio(a,b):                                    # deslocamento (dy,dx) de b para casar com a
    f=lambda z:np.fft.fft2((z-z.mean())*np.outer(np.hanning(z.shape[0]),np.hanning(z.shape[1])))
    c=np.fft.fftshift(np.fft.ifft2((x:=f(a)*np.conj(f(b)))/(abs(x)+1e-6)).real); i,j=np.unravel_index(c.argmax(),c.shape)
    def s(m,k,z): return k if not 0<k<len(z)-1 else k+0.5*(z[k-1]-z[k+1])/(z[k-1]-2*z[k]+z[k+1]-1e-12)
    return s(c,i,c[:,j])-c.shape[0]//2, s(c,j,c[i])-c.shape[1]//2
base=np.asarray(Image.open("base.png").convert("RGB")).copy(); g=lambda q,r:q[r].mean(2)
PRED=np.s_[480:610,560:1540]; MAST=np.s_[400:600,60:112]; RAMPA=np.s_[560:612,90:200]; HALL=np.s_[560:606,560:620]
agua,band,ram,hal,dv=[],[],[],[],[]
for q in quadros():
    d=desvio(g(base,PRED),g(q,PRED)); m=desvio(g(base,MAST),g(q,MAST)); m=m if max(map(abs,m))<20 else d; dv.append((*d,*m))
    agua.append(desloca(q[Y0:],(*d,0),order=1,mode="nearest")); band.append(desloca(q[200:620,:124],(*m,0),order=1,mode="nearest"))
    ram.append(desloca(q[RAMPA],(*d,0),order=1,mode="nearest")); hal.append(desloca(q[HALL],(*d,0),order=1,mode="nearest"))
dv=np.array(dv); print("quadros",len(agua),"desvio max predio",abs(dv[:,:2]).max(0).round(1),"mastro",abs(dv[:,2:]).max(0).round(1)); assert len(agua)==N+F
def masc(*pol,cresce=0,suave=4):
    i=Image.new("L",(W,H)); d=ImageDraw.Draw(i); [d.polygon(p,fill=255) for p in pol]
    if cresce: i=i.filter(ImageFilter.MaxFilter(2*cresce+1))
    return np.asarray(i.filter(ImageFilter.GaussianBlur(suave)),np.float32)[...,None]/255
for r,v in ((RAMPA,ram),(HALL,hal)):                 # mediana no tempo apaga quem anda
    h,w=base[r].shape[:2]; m=np.zeros((h,w),np.float32); m[8:-8,8:-8]=1; m=np.asarray(Image.fromarray((m*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)),np.float32)[...,None]/255
    base[r]=(np.median(np.stack(v[::4]),0)*m+base[r]*(1-m)).astype(np.uint8)
FIXO=masc([(858,178),(893,168),(893,155),(900,168),(937,184),(937,160),(980,150),(1060,218),(1064,388),(1180,378),(1290,376),(1400,382),(1452,393),(1468,407),(1458,428),(1384,484),(1560,474),(1700,464),(1880,452),(1885,440),(1920,440),(1920,1080),(0,1080),(0,536),(180,512),(280,498),(350,500),(360,522),(455,526),(480,515),(510,497),(550,486),(590,484),(630,492),(660,507),(686,524),(864,514)],cresce=3,suave=5)
BAND=masc([(0,212),(122,212),(122,610),(0,610)],suave=6)
AGUA=masc([(0,768),(200,738),(300,727),(600,690),(900,651),(1165,613),(1250,606),(1545,608),(1640,630),(1920,684),(1920,1080),(0,1080)],suave=3)
AGUA=np.maximum(AGUA,masc([(130,634),(350,628),(350,656),(130,652)],[(382,626),(860,616),(700,634),(560,648),(382,656)],suave=3))
plano=base.astype(np.float32); s=(FIXO[...,0]>.02)|(np.arange(W)[None,:]<118)&(np.arange(H)[:,None]>205)
v=(~s).astype(np.float32); R=lambda z,q:np.asarray(Image.fromarray(z).resize(q,Image.BOX if q[0]<z.shape[1] else Image.BICUBIC))
cheio=np.zeros_like(plano); falta=np.ones((H,W),np.float32)       # preenche o ceu atras do predio do detalhe fino ao borrado, sem riscos
for k in (4,8,16,32,64,128,256):
    q=(W//k,max(1,H//k)); pw=np.clip(R(R(v,q),(W,H)),0,1); g3=np.stack([R(R(plano[...,c]*v,q),(W,H)) for c in range(3)],2)/np.maximum(pw,1e-3)[...,None]
    u=falta*np.clip(pw*3-.3,0,1); cheio+=g3*u[...,None]; falta=falta-u
cheio+=plano[:200].mean((0,1))*falta[...,None]
m=np.asarray(Image.fromarray(((~s)*255).astype(np.uint8)).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(4)),np.float32)[...,None]/255*(~s)[...,None]
plano=np.clip(plano*m+cheio*(1-m),0,255)
ceu=plano[:560]; X=np.arange(W)
def anda(dx):
    x=np.clip(X-dx,0,W-1.001); i=x.astype(int); f=(x-i)[None,:,None].astype(np.float32); return ceu[:,i]*(1-f)+ceu[:,i+1]*f
def ciclo(v,n):
    n%=N; a=v[n+F].astype(np.float32) if n<N-F else None
    if a is not None: return a
    t=(n-(N-F))/F; t=t*t*(3-2*t); return v[n+F].astype(np.float32)*(1-t)+v[n-(N-F)].astype(np.float32)*t
def quadro(n):
    r=base.astype(np.float32); p=n/T; q=(p+.5)%1; w=.5-.5*np.cos(2*np.pi*p)
    c=anda(AMP*(p-.5))*w+anda(AMP*(q-.5))*(1-w); f=FIXO[:560]; r[:560]=r[:560]*f+c*(1-f)
    b=BAND[200:620,:124]; r[200:620,:124]=r[200:620,:124]*(1-b)+ciclo(band,n)*b
    a=AGUA[Y0:]; r[Y0:]=r[Y0:]*(1-a)+ciclo(agua,n)*a; return np.clip(r,0,255).astype(np.uint8)
if "--prova" in sys.argv:
    q=[quadro(i) for i in (0,180,215,216,T//2,T-1)]; Image.fromarray(np.vstack([np.hstack(q[:3])[::2,::2],np.hstack(q[3:])[::2,::2]])).save("prova.png"); Image.fromarray(q[4]).save("prova1.png")
    d=lambda a,b:float(abs(a.astype(int)-b).mean().round(2)); print("quadro a quadro normal",d(quadro(100),quadro(101)),"emenda",d(q[5],q[0]),"emenda da agua",d(q[2],q[3])); sys.exit()
e=sp.Popen(["ffmpeg","-v","error","-y","-threads","2","-f","rawvideo","-pix_fmt","rgb24","-s","1920x1080","-r","24","-i","-","-vf","split=3[a][b][c];[a][b][c]hstack=3,format=nv12","-c:v","vp9_qsv","-b:v","12M","-maxrate","20M","-g","648","natural3.webm"],stdin=sp.PIPE,creationflags=IDLE)
for n in range(T): e.stdin.write(quadro(n).tobytes())
e.stdin.close(); assert e.wait()==0; Image.fromarray(quadro(T//2)).save("natural.jpg",quality=93); print("pronto",os.path.getsize("natural3.webm")/1e6,"MB")
