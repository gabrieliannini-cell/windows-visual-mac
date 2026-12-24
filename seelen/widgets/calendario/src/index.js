import { Widget, invoke } from "@seelen-ui/lib";
import { grade, proximos } from "./datas.js";
import eventos from "./eventos.json";

const SEMANA = ["D", "S", "T", "Q", "Q", "S", "S"];
const fmtHora = new Intl.DateTimeFormat("pt-BR", { hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
const fmtData = new Intl.DateTimeFormat("pt-BR", { weekday: "long", day: "numeric", month: "long" });
const fmtMes = new Intl.DateTimeFormat("pt-BR", { month: "long" });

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
    const posicionar = () => {
      const r = cal.getBoundingClientRect(), k = window.devicePixelRatio;
      return w.setPosition({ left: 16, top: 52, right: 16 + Math.ceil(r.width * k), bottom: 52 + Math.ceil(r.height * k) });
    };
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
