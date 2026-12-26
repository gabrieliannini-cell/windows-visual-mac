import { Widget, invoke, SeelenCommand } from "@seelen-ui/lib";
import { grade, proximos } from "./datas.js";
import eventos from "./eventos.json";

const SEMANA = Array.from({ length: 7 }, (_, i) => new Intl.DateTimeFormat(navigator.language, { weekday: "narrow" }).format(new Date(2023, 0, 1 + i)));
const fmtHora = new Intl.DateTimeFormat(navigator.language, { hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
const fmtData = new Intl.DateTimeFormat(navigator.language, { weekday: "long", day: "numeric", month: "long" });
const fmtMes = new Intl.DateTimeFormat(navigator.language, { month: "long" });

let horaEl, dataEl, mesEl, gradeEl, agendaEl, diaChave = "", timer;

function montarGrade(agora) {
  const hoje = agora.getDate();
  mesEl.textContent = fmtMes.format(agora);
  gradeEl.replaceChildren();
  for (const semana of grade(agora.getFullYear(), agora.getMonth() + 1)) {
    for (const dia of semana) {
      const celula = document.createElement("div");
      celula.className = "dia";
      if (dia !== null) {
        const iso = `${agora.getFullYear()}-${String(agora.getMonth() + 1).padStart(2, "0")}-${String(dia).padStart(2, "0")}`;
        if (eventos.dias[iso]) celula.classList.add("tem");
        const span = document.createElement("span");
        span.textContent = dia;
        if (dia === hoje) span.className = "hoje";
        celula.appendChild(span);
      }
      gradeEl.appendChild(celula);
    }
  }
}

function atualizar() {
  const agora = new Date();
  horaEl.textContent = fmtHora.format(agora);
  dataEl.textContent = fmtData.format(agora);
  agendaEl.replaceChildren(...proximos(eventos.dias, agora, 3).map((e) => {
    const ev = document.createElement("div"), corpo = document.createElement("div"), a = document.createElement("div"), b = document.createElement("div");
    ev.className = "ev"; a.className = "t"; b.className = "q";
    a.textContent = e.titulo; b.textContent = `${e.quando}, ${e.ini ? `${e.ini} – ${e.fim}` : "dia inteiro"}`;
    corpo.append(a, b); ev.append(corpo); return ev;
  }));
  agendaEl.hidden = !agendaEl.childElementCount;
  const chave = agora.toDateString();
  if (chave !== diaChave) {
    diaChave = chave;
    montarGrade(agora);
  }
  // alinhado à virada do minuto
  clearTimeout(timer);
  timer = setTimeout(atualizar, 60000 - (agora.getSeconds() * 1000 + agora.getMilliseconds()) + 20);
}

function montarDom() {
  const cal = document.getElementById("cal");
  cal.innerHTML = `
    <div id="hora"></div>
    <div id="data"></div>
    <div id="mes"></div>
    <div id="semana">${SEMANA.map((l) => `<span>${l}</span>`).join("")}</div>
    <div id="grade"></div>
    <div id="agenda"></div>`;
  horaEl = document.getElementById("hora");
  dataEl = document.getElementById("data");
  mesEl = document.getElementById("mes");
  gradeEl = document.getElementById("grade");
  agendaEl = document.getElementById("agenda");
  return cal;
}

const PADRAO = { x: 16, y: 52 }, CHAVE = "calendario-posicao";

// posicao salva, se ainda cair em algum monitor ligado; senao, a padrao
async function lerPosicao() {
  try {
    const p = JSON.parse(localStorage.getItem(CHAVE));
    if (!p) return PADRAO;
    const telas = await invoke(SeelenCommand.SystemGetMonitors);
    const cabe = telas.some(({ rect: r }) => p.x >= r.left - 100 && p.x < r.right - 100 && p.y >= r.top && p.y < r.bottom - 60);
    return cabe ? p : PADRAO;
  } catch (e) {
    console.error(e);
    return PADRAO;
  }
}

// segurar e mover arrasta (o Windows cuida do movimento); clique curto continua abrindo a agenda
function ligarArraste(w, cal) {
  let inicio = null, arrastando = false;
  cal.addEventListener("pointerdown", (e) => { if (e.button === 0) inicio = [e.screenX, e.screenY]; });
  cal.addEventListener("pointerup", () => { inicio = null; });
  cal.addEventListener("pointermove", (e) => {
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
    const w = Widget.self;
    const cal = montarDom();
    cal.style.cursor = "pointer";
    cal.addEventListener("click", () => invoke("trigger_widget", { payload: { id: "@gabriel/agenda" } }).catch(console.error));
    atualizar();
    document.addEventListener("visibilitychange", () => {
      if (!document.hidden) atualizar();
    });

    await w.init({ autoSizeByContent: cal, saveAndRestoreLastRect: false, useThemes: false });
    await w.ready();
    // tamanho medido aqui: com a CPU cheia o ajuste automatico pode nao chegar e a janela fica 800x600
    const posicionar = async () => {
      const r = cal.getBoundingClientRect(), k = window.devicePixelRatio, { x, y } = await lerPosicao();
      return w.setPosition({ left: x, top: y, right: x + Math.ceil(r.width * k), bottom: y + Math.ceil(r.height * k) });
    };
    ligarArraste(w, cal);
    await posicionar();
    setTimeout(async () => {
      try {
        await posicionar();
      } catch (e) {
        console.error(e);
      }
    }, 3000);
  } catch (e) {
    console.error(e);
  }
})();
