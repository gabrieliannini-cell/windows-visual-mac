"""EXEMPLO: ajuste antes de usar (nao testado de ponta a ponta).
Aplica o visual Mac no Seelen. Uso: python instalar.py [--monitor ID ...] | python instalar.py --desfazer
--monitor: codigo de um monitor auxiliar (a chave em monitorsV3 do settings.json do Seelen). Sem ele, os monitores extras nao recebem o dock ajustado.
Ficheiros usados ao lado deste: ok.json (obrigatorio) e icones/ (PNG). ferramentas.json e opcional.
"""
import json, os, shutil, subprocess, sys, time, uuid
from pathlib import Path
from urllib.parse import quote
import yaml
A = Path(__file__).parent; R = A.parent; D = Path(os.environ["APPDATA"])/"com.seelen.seelen-ui"; BK = A/"antes"
MON = [sys.argv[i + 1] for i, a in enumerate(sys.argv[:-1]) if a == "--monitor"]
ARQ = ["settings.json", "data/seelen-weg/state.yml", "data/seelen-fancy-toolbar/state.yml"]
def reiniciar(acao):
    subprocess.run(["taskkill", "/F", "/IM", "seelen-ui.exe"], capture_output=True); acao()   # o servico dele reabre sozinho
if "--desfazer" in sys.argv:
    reiniciar(lambda: [shutil.copy2(BK/a.replace("/", "_"), D/a) for a in ARQ]); print("voltou"); sys.exit()
BK.mkdir(exist_ok=True)
for a in ARQ:
    if not (BK/a.replace("/", "_")).exists(): shutil.copy2(D/a, BK/a.replace("/", "_"))
ok = json.loads((A/"ok.json").read_text(encoding="utf-8")) if (A/"ok.json").exists() else {}; PIN = Path(os.environ["APPDATA"])/r"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
sm = Path(os.environ["APPDATA"])/r"Microsoft\Windows\Start Menu"; fus = next(iter(sm.rglob("Autodesk Fusion*.lnk")), None); print("fusion:", fus)
umid = {"chrome": ["Chrome"], "explorer": ["Microsoft.Windows.Explorer"], "claude": ["Claude_pzs8sxrjxfjjc!Claude"], "discord": ["com.squirrel.Discord.Discord"], "firefox": ["308046B0AF4A39CB"]}
extra = {"chrome": [PIN/"Google Chrome.lnk"], "explorer": [PIN/"File Explorer.lnk", r"C:\WINDOWS\explorer.exe"], "fusion": [fus] if fus else []}
ent = []
for i, exe in ok.items():
    ic = {"base": i + ".png", "isAproximatelySquare": True}
    ent += [{"type": "unique", "umid": u, "icon": ic} for u in umid.get(i, [])] + [{"type": "unique", "path": str(p), "icon": ic} for p in [exe, *extra.get(i, [])]]
ent += [{"type": "unique", **k, "icon": {"base": "config.png", "isAproximatelySquare": True}} for k in ({"umid": "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel"}, {"path": r"C:\Windows\ImmersiveControlPanel\SystemSettings.exe"})]
FER = json.loads((A/"ferramentas.json").read_text(encoding="utf-8")) if (A/"ferramentas.json").exists() else []
ent += [{"type": "unique", **k, "icon": {"base": f["icone"], "isAproximatelySquare": True}} for f in FER for k in [{"umid": u} for u in f["umids"]] + [{"path": x} for x in f["paths"]]]
def pasta(rel, meta, arquivos):
    p = D/rel; shutil.rmtree(p, ignore_errors=True); p.mkdir(parents=True)
    if meta: (p/"metadata.yml").write_text(yaml.safe_dump(meta, allow_unicode=True, sort_keys=False), encoding="utf-8")
    for f in arquivos: shutil.copy2(f, p)
pasta("iconpacks/mac-gabriel", {"id": "@gabriel/mac-icones", "metadata": {"displayName": "Mac", "description": "Icones em placa"}, "entries": ent}, (A/"icones").glob("*.png"))
# Layered (HTML) em vez de Video: o Seelen pausa fundos Video com janela cobrindo a tela ou 3 min sem mouse
VID = "http://asset.localhost/" + quote(str(D/"wallpapers/congresso/natural_longo.webm"), safe="")
pasta("wallpapers/congresso", {"id": "@gabriel/congresso", "metadata": {"displayName": "Congresso Nacional", "description": "Video: Joao Pavese, Pexels 30179035"}, "type": "Layered", "thumbnailFilename": "natural.jpg",
    "html": f'<video autoplay loop muted playsinline preload="auto" src="{VID}"></video>', "css": "video { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }"}, [R/"fundo/congresso/natural_longo.webm", R/"fundo/congresso/natural.jpg"])
for v in ("ondas-video", "ondas-parado", "brasilia"): shutil.rmtree(D/"wallpapers"/v, ignore_errors=True)
CAL = R/"seelen/widgets/calendario/pronto"
if (CAL/"index.js").exists(): shutil.rmtree(D/"widgets/calendario", ignore_errors=True); shutil.copytree(CAL, D/"widgets/calendario")
shutil.rmtree(D/"widgets/central", ignore_errors=True); shutil.copytree(R/"seelen/widgets/central/pronto", D/"widgets/central")
shutil.rmtree(D/"widgets/agenda", ignore_errors=True); shutil.copytree(R/"seelen/widgets/agenda/pronto", D/"widgets/agenda")
shutil.rmtree(D/"themes/mac-gabriel", ignore_errors=True); shutil.copytree(R/"seelen/tema", D/"themes/mac-gabriel")
V = str(uuid.uuid5(uuid.NAMESPACE_DNS, "congresso"))
s = json.loads((D/"settings.json").read_text(encoding="utf-8"))
s.update(seasonEvents=False, activeThemes=["@default/theme", "@gabriel/mac"], activeIconPacks=["@system/icon-pack", "@gabriel/mac-icones"], dateFormat="ddd D MMM  HH:mm",
    wallpaperCollections=[{"id": V, "name": "Congresso", "wallpapers": ["@gabriel/congresso"]}])
w = s.setdefault("byWidget", {})
w["@seelen/wallpaper-manager"] = {"enabled": True, "defaultCollection": V, "showPausedMessage": False, "multimonitorBehaviour": "Extend"}  # um video so para os 3 monitores: sempre no mesmo instante
w["@seelen/fancy-toolbar"] = {"enabled": True, "itemSize": 26, "padding": 4, "hideMode": "On-Overlap", "delayToShow": 700, "delayToHide": 200}
w["@seelen/weg"] = {"enabled": True, "size": 56, "padding": 6, "margin": 8, "spaceBetweenItems": 4, "showInstanceCounter": False, "delayToShow": 0}
# auxiliares (escala 100%): dock 25% maior para ficar igual ao do notebook (escala 125%), sem barra de cima
if MON: s["monitorsV3"] = {m: {"byWidget": {"@seelen/weg": {**w["@seelen/weg"], "size": 70, "padding": 8, "margin": 10, "spaceBetweenItems": 5}, "@seelen/fancy-toolbar": {**w["@seelen/fancy-toolbar"], "enabled": False}}}
    for m in MON}
w["@gabriel/calendario"] = {"enabled": True}
w["@gabriel/central"] = {"enabled": True}
w["@gabriel/agenda"] = {"enabled": True}
s["shortcuts"] = {"enabled": False}  # atalhos do Seelen desligados; a tecla Windows sozinha e anulada pelo Bolinhas
dock = yaml.safe_load((BK/"data_seelen-weg_state.yml").read_text(encoding="utf-8")); c = [x for x in dock["center"] if x.get("displayName") != "Firefox"]
for x in c:
    if x.get("displayName") == "Claude": x["pinned"] = True
for i, n in (("fusion", "Autodesk Fusion"), ("studio", "Studio 2.0")):
    p = str(fus) if i == "fusion" and fus else ok.get(i)
    if not (i in ok and Path(p).exists()): print("pulei", n); continue
    c.append({"type": "AppOrFile", "id": str(uuid.uuid4()), "displayName": n, "umid": umid.get(i, [None])[0], "path": p, "pinned": True, "preventPinning": False,
        "relaunch": {"command": ok[i], "args": None, "workingDir": str(Path(ok[i]).parent), "icon": None}})
CFG = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel"
c.append({"type": "AppOrFile", "id": str(uuid.uuid4()), "displayName": "Configurações", "umid": CFG, "path": r"C:\Windows\ImmersiveControlPanel\SystemSettings.exe", "pinned": True, "preventPinning": False, "relaunch": {"command": r"C:\Windows\explorer.exe", "args": "ms-settings:", "workingDir": None, "icon": None}})
sep = lambda: {"type": "Separator", "id": str(uuid.uuid4())}
dock["center"] = [*c, sep()]; dock["right"] = [x for x in dock["right"] if x.get("type") != "Media"]
dock["left"] = [x for x in dock["left"] if x.get("plugin") != "@default/weg-show-desktop"]
bar = yaml.safe_load((BK/"data_seelen-fancy-toolbar_state.yml").read_text(encoding="utf-8")); r = bar["right"]
BAT = '''if (!batteries.length) return "";
const p = Math.round(batteries.reduce((a, b) => a + b.percentage, 0) / batteries.length);
const cor = p >= 70 ? "#30D158" : p >= 40 ? "#FFD60A" : p >= 20 ? "#FF9F0A" : "#FF453A";
const nome = power.acLineStatus === 1 ? "PiBatteryChargingFill" : p >= 70 ? "PiBatteryFullFill" : p >= 40 ? "PiBatteryMediumFill" : p >= 20 ? "PiBatteryLowFill" : "PiBatteryWarningFill";
return Group({ style: { color: cor, "--bat": cor }, content: Icon({ name: nome }) });'''
# um so botao: clique abre os ajustes (Wi-Fi, Bluetooth, som, brilho); botao direito abre a bandeja
AJ = 'return Button({ content: Image({ path: "%s" }), onClick: `trigger("@gabriel/central");`, onContextMenu: `trigger("@seelen/system-tray");` })' % str(A/"icones/central.png").replace("\\", "\\\\")
DICA = '''if (!batteries.length) return "";
const p = Math.round(batteries.reduce((a, b) => a + b.percentage, 0) / batteries.length), b = batteries[0], naTomada = power.acLineStatus === 1;
const s = naTomada ? b.timeToFull : b.timeToEmpty, m = s ? Math.round(s / 60) : 0;
const resta = m ? (m >= 60 ? Math.floor(m / 60) + " h " : "") + (m % 60) + " min" : "";
return p + "%\\n" + (naTomada ? (p >= 99 ? "Carregada"   : resta ? resta + " para carregar" : "Na tomada") : resta ? resta + " restantes" : "Calculando o tempo restante");'''
def item(scopes, tpl, dica=None): return {"id": str(uuid.uuid4()), "scopes": scopes, "template": tpl, "render": None, "canvasSize": None, "tooltip": dica, "badge": None, "onClick": None, "onWheelUp": None, "onWheelDown": None, "style": {}, "remoteData": {}}
bar["left"] = []; bar["center"] = []; bar["right"] = [item(["Power"], BAT, DICA), item([], AJ)]
def gravar():
    (D/ARQ[0]).write_text(json.dumps(s, indent=1), encoding="utf-8")
    for a, v in ((ARQ[1], dock), (ARQ[2], bar)): (D/a).write_text(yaml.safe_dump(v, allow_unicode=True, sort_keys=False), encoding="utf-8")
reiniciar(gravar); print("aplicado", len(ent), "entradas de icone,", len(c), "itens no dock")
