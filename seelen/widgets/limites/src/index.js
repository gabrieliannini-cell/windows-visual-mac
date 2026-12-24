import { Widget, invoke, SeelenCommand } from "@seelen-ui/lib";
import { lerLimites, resumoJanela, rodape } from "./logica.js";

const CHAVE = "limites-posicao";
let w, cardEl, timer, alturaAnterior = -1;

function el(tag, classe, texto) {
  const e = document.createElement(tag);
  if (classe) e.className = classe;
  if (texto !== undefined) e.textContent = texto;
  return e;
}

async function lerDados() {
  try {
    return lerLimites(await invoke(SeelenCommand.ReadFile, { filename: "limites.json" }));
  } catch {
    return null;
  }
}

function desenhar(dados, agora) {
  const nodos = [el("div", "titulo", "LIMITES DO CLAUDE")];
  if (!dados) {
    nodos.push(el("div", "rodape", "Aguardando dados do Claude"));
  } else {
    for (const j of dados.janelas) {
      const r = resumoJanela(j, agora);
      const preench = el("div", "preench");
      preench.style.width = `${Math.min(r.pct, 100)}%`;
      preench.style.background = r.cor;
      const valor = el("div", "valor");
      valor.append(el("span", "pct", `${r.pct}%`), el("span", "usado", "usado"));
      const janela = el("div", "janela");
      janela.append(el("div", "nome", r.nome), valor, el("div", "barra", undefined), el("div", "renova", r.renova));
      janela.querySelector(".barra").append(preench);
      nodos.push(janela);
    }
    const f = rodape(dados.atualizado, agora);
    nodos.push(el("div", f.atrasado ? "rodape atrasado" : "rodape", f.texto));
  }
  cardEl.replaceChildren(...nodos);
}

async function atualizar() {
  try {
    const dados = await lerDados();
    desenhar(dados, new Date());
    clearTimeout(timer);
    timer = setTimeout(atualizar, dados ? 60000 : 5000);
    const altura = Math.round(cardEl.getBoundingClientRect().height);
    if (altura !== alturaAnterior) {
      alturaAnterior = altura;
      await posicionar();
    }
  } catch (e) {
    console.error(e);
  }
}

// posicao salva se ainda cair num monitor ligado; senao canto superior direito do monitor principal
async function lerPosicao(largura) {
  try {
    const telas = await invoke(SeelenCommand.SystemGetMonitors);
    const p = JSON.parse(localStorage.getItem(CHAVE));
    const cabe = p && telas.some(({ rect: r }) => p.x >= r.left - 100 && p.x < r.right - 100 && p.y >= r.top && p.y < r.bottom - 60);
    if (cabe) return p;
    const principal = telas.find((t) => t.isPrimary) ?? telas[0];
    return { x: principal.rect.right - largura - 16, y: principal.rect.top + 52 };
  } catch (e) {
    console.error(e);
    return { x: 16, y: 52 };
  }
}

async function posicionar() {
  const r = cardEl.getBoundingClientRect(), k = window.devicePixelRatio;
  const largura = Math.ceil(r.width * k), altura = Math.ceil(r.height * k);
  const { x, y } = await lerPosicao(largura);
  return w.setPosition({ left: x, top: y, right: x + largura, bottom: y + altura });
}

// segurar e mover arrasta (o Windows cuida do movimento); sem acao de clique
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
    cardEl = document.getElementById("cal");
    await w.init({ autoSizeByContent: cardEl, saveAndRestoreLastRect: false, useThemes: false });
    await w.ready();
    ligarArraste();
    await atualizar();
    document.addEventListener("visibilitychange", () => {
      if (!document.hidden) atualizar();
    });
    setTimeout(() => posicionar().catch(console.error), 3000);
  } catch (e) {
    console.error(e);
  }
})();
