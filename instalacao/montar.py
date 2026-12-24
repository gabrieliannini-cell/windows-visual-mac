"""EXEMPLO: ajuste antes de usar. Monta instalacao/pacote a partir do que esta aplicado neste usuario.
Uso: python montar.py CAMINHO_DO_index.js_LIMPO (o calendario sem compromissos pessoais)."""
import json, os, re, shutil, sys, yaml
from pathlib import Path
A=Path(__file__).parent; P=A/"pacote"; D=Path(os.environ["APPDATA"])/"com.seelen.seelen-ui"; G=Path.home()
shutil.rmtree(P,ignore_errors=True); (P/"seelen/data").mkdir(parents=True)
for a,b in (("iconpacks","mac-gabriel"),("themes","mac-gabriel"),("wallpapers","congresso"),("widgets","calendario"),("widgets","central"),("widgets","agenda")): shutil.copytree(D/a/b,P/"seelen"/a/b)
shutil.copy2(sys.argv[1],P/"seelen/widgets/calendario/index.js")   # calendario sem os compromissos pessoais do dono
s=json.loads((D/"settings.json").read_text(encoding="utf-8")); (P/"seelen/settings.json").write_text(json.dumps(s,indent=1),encoding="utf-8")
(P/"Imagens").mkdir(); shutil.copy2(A/"icones/central.png",P/"Imagens"); shutil.copy2(A.parent/"fundo/congresso/curto.jpg",P/"Imagens")
pj=r"__PERFIL__\AppData\Local\VisualMac\Imagens\central.png"
for n in ("seelen-weg","seelen-fancy-toolbar"):
    t=yaml.safe_load((D/"data"/n/"state.yml").read_text(encoding="utf-8"))
    if n=="seelen-weg":
        t["center"]=[x for x in t["center"] if x.get("displayName")!="Claude"]
        for x in t["center"]:
            if x.get("umid")=="Chrome" or "Chrome" in str(x.get("displayName")): x["path"]=r"C:\Program Files\Google\Chrome\Application\chrome.exe"; assert Path(x["path"]).exists()
            if "xplorer" in str(x.get("displayName")): x["path"]=r"C:\Windows\explorer.exe"
    def r(x):
        if isinstance(x,dict): return {k:r(v) for k,v in x.items()}
        if isinstance(x,list): return [r(v) for v in x]
        if isinstance(x,str):
            x=re.sub(r'Image\(\{ path: "[^"]*central\.png" \}\)',lambda m:'Image({ path: "__TPL__" })',x)
            return x.replace(str(G),"__PERFIL__").replace("__TPL__","__PERFILT__\\\\AppData\\\\Local\\\\VisualMac\\\\Imagens\\\\central.png")
        return x
    j=json.dumps(r(t),indent=1,ensure_ascii=False,default=str).replace("__PERFILT__","__PERFIL2__").replace("__PERFIL__","__PERFILJ__")
    (P/"seelen/data"/n).mkdir(); (P/"seelen/data"/n/"state.yml").write_text(j,encoding="utf-8")
m=P/"seelen/iconpacks/mac-gabriel/metadata.yml"; m.write_text(m.read_text(encoding="utf-8").replace(str(G),"__PERFIL__"),encoding="utf-8")
(P/"Bolinhas").mkdir(); shutil.copy2(G/"Bolinhas/Bolinhas.exe",P/"Bolinhas")
(P/"SomTeclas").mkdir(); [shutil.copy2(G/"SomTeclas"/f,P/"SomTeclas") for f in ("SomTeclas.exe","config.txt")]; shutil.copytree(G/"SomTeclas/sons",P/"SomTeclas/sons")
shutil.copytree(G/"CursorMac",P/"Cursor")
c=(A.parent/"cursor/cursor.py").read_text(encoding="utf-8"); (P/"cursor.json").write_text(json.dumps(eval(re.search(r"^M=(\{.*\})$",c,re.M)[1])),encoding="ascii")
(P/"seelen-manifesto.txt").write_text(r"C:\Program Files\WindowsApps\Seelen.SeelenUI_2.9.0.0_x64__p6yyn03m1894e\AppxManifest.xml",encoding="ascii")
for f in ("aplicar.ps1","desfazer.ps1"): shutil.copy2(A/f,P)
ruim=[str(f.relative_to(P)) for f in P.rglob("*") if f.is_file() and f.suffix in(".yml",".json",".js",".txt",".css",".html") and re.search(rb"Users.{1,4}"+re.escape(G.name).encode()+rb"|@gmail|scratch-work",f.read_bytes())]
print("arquivos",sum(1 for f in P.rglob("*") if f.is_file()),"MB",round(sum(f.stat().st_size for f in P.rglob("*") if f.is_file())/1e6,1),"com dados do Gabriel:",ruim)
