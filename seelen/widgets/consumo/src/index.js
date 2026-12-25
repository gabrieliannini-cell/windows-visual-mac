import { Widget, invoke, SeelenCommand } from "@seelen-ui/lib";
import { itens } from "./logica.js";

const CHAVE = "consumo-posicao";
let w, cardEl;

function el(classe, texto) {
  const e = document.createElement("span");
  e.className = classe;
  e.textContent = texto;
  return e;
}

async function atualizar() {
  const texto = await invoke(SeelenCommand.ReadFile, { filename: "consumo.json" }).catch(() => null);
  cardEl.replaceChildren(...itens(texto, Date.now()).map((i) => {
    const caixa = el("item", ""), valor = el("valor", i.valor);
    valor.style.color = i.cor;
    caixa.append(el("nome", i.nome), valor);
    return caixa;
  }));
}

// posicao salva; senao canto superior direito do monitor principal
async function lerPosicao(largura) {
  const telas = await invoke(SeelenCommand.SystemGetMonitors);
  const cabe = (p) => p && telas.some(({ rect: r }) => p.x >= r.left - 100 && p.x < r.right - 100 && p.y >= r.top && p.y < r.bottom - 40);
  const salva = JSON.parse(localStorage.getItem(CHAVE));
  if (cabe(salva)) return salva;
  const { rect } = telas.find((t) => t.isPrimary) ?? telas[0];
  return { x: rect.right - largura - 16, y: rect.top + 52 };
}

async function posicionar() {
  const r = cardEl.getBoundingClientRect(), k = window.devicePixelRatio;
  const largura = Math.ceil(r.width * k), altura = Math.ceil(r.height * k);
  const { x, y } = await lerPosicao(largura);
  return w.setPosition({ left: x, top: y, right: x + largura, bottom: y + altura });
}

// segurar e mover arrasta (o Windows cuida do movimento)
function ligarArraste() {
  let inicio = null, arrastando = false;
  cardEl.addEventListener("pointerdown", (e) => { if (e.button === 0) inicio = [e.screenX, e.screenY]; });
  cardEl.addEventListener("pointerup", () => { inicio = null; });
  cardEl.addEventListener("pointermove", (e) => {
    if (!(e.buttons & 1)) {
      inicio = null;
      if (arrastando) setTimeout(() => { arrastando = false; }, 500);
      return;
    }
    if (!inicio || Math.hypot(e.screenX - inicio[0], e.screenY - inicio[1]) < 5) return;
    inicio = null;
    arrastando = true;
    w.window.startDragging().catch(console.error);
  });
  w.window.onMoved(({ payload: { x, y } }) => {
    if (arrastando) localStorage.setItem(CHAVE, JSON.stringify({ x, y }));
  }).catch(console.error);
}

(async () => {
  try {
    w = Widget.self;
    cardEl = document.getElementById("consumo");
    await w.init({ autoSizeByContent: cardEl, saveAndRestoreLastRect: false, useThemes: false });
    await w.ready();
    ligarArraste();
    await atualizar();
    setInterval(() => atualizar().catch(console.error), 3000);
    await posicionar();
    setTimeout(() => posicionar().catch(console.error), 3000);
  } catch (e) {
    console.error(e);
  }
})();
