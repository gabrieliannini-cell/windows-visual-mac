import { Widget, invoke } from "@seelen-ui/lib";
import eventosLocais from "./eventos.json";
import { iso, addDias, addMeses, grade } from "./datas.js";

const MESES = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];
const DIAS_CURTOS = ["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"];
const DIAS_LONGOS = ["domingo", "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado"];
const MAX_PILULAS = 3;

const widget = Widget.self;
const estado = {
  sel: new Date(),
  vista: localStorage.getItem("agenda.vista") || "mes",
  ocultas: new Set(JSON.parse(localStorage.getItem("agenda.ocultas") || "[]")),
  dados: eventosLocais,
  porDia: new Map(),
};
let app, lateral, titulo, corpo, balao;

// Cria elemento; filhos string viram textNode (nada de innerHTML com dados externos)
function el(tag, attrs = {}, ...filhos) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (k === "on") for (const [ev, fn] of Object.entries(v)) e.addEventListener(ev, fn);
    else if (k === "cor") e.style.setProperty("--c", v);
    else if (k === "cls") e.className = v;
    else if (v !== false && v !== null) e.setAttribute(k, v === true ? "" : v);
  }
  e.append(...filhos.filter((f) => f !== null && f !== false).map((f) => (typeof f === "string" ? document.createTextNode(f) : f)));
  return e;
}

const corDe = (id) => {
  const a = estado.dados.agendas.find((x) => x.id === id);
  return a && /^#[0-9a-f]{6}$/i.test(a.cor) ? a.cor : "#0A84FF";
};
const nomeDe = (id) => estado.dados.agendas.find((x) => x.id === id)?.nome || "";

function indexar() {
  estado.porDia = new Map();
  for (const ev of estado.dados.eventos || []) {
    if (!estado.porDia.has(ev.dia)) estado.porDia.set(ev.dia, []);
    estado.porDia.get(ev.dia).push(ev);
  }
  for (const lista of estado.porDia.values()) {
    lista.sort((a, b) => (a.ini || "").localeCompare(b.ini || "") || a.titulo.localeCompare(b.titulo));
  }
}

const eventosDo = (d) => (estado.porDia.get(iso(d)) || []).filter((ev) => !estado.ocultas.has(ev.agenda));
const horario = (ev) => (ev.ini ? `${ev.ini} – ${ev.fim}` : "Dia inteiro");

function fecharBalao() {
  balao.hidden = true;
  balao.replaceChildren();
}

// Balão com título, hora e local, ancorado na pílula clicada
function abrirBalao(ev, alvo) {
  const r = alvo.getBoundingClientRect(), base = app.getBoundingClientRect();
  balao.replaceChildren(
    el("div", { cls: "b-titulo" }, ev.titulo),
    el("div", { cls: "b-linha" }, `${horario(ev)} · ${ev.dia.slice(8)}/${ev.dia.slice(5, 7)}`),
    ev.local ? el("div", { cls: "b-linha" }, ev.local) : null,
    el("div", { cls: "b-agenda", cor: corDe(ev.agenda) }, nomeDe(ev.agenda)),
  );
  balao.hidden = false;
  const x = Math.min(Math.max(r.left - base.left, 8), base.width - 268);
  const y = r.bottom - base.top + 6 + balao.offsetHeight > base.height ? r.top - base.top - balao.offsetHeight - 6 : r.bottom - base.top + 6;
  balao.style.left = `${x}px`;
  balao.style.top = `${y}px`;
}

function pilula(ev, mostrarHora = true) {
  const b = el("button", { cls: "pilula", cor: corDe(ev.agenda), type: "button" },
    mostrarHora && ev.ini ? el("b", {}, ev.ini) : null,
    ev.titulo,
  );
  b.setAttribute("aria-label", `${ev.titulo}, ${horario(ev)}${ev.local ? ", " + ev.local : ""}`);
  b.addEventListener("click", (e) => {
    e.stopPropagation();
    abrirBalao(ev, b);
  });
  return b;
}

function vistaMes() {
  const d = estado.sel, hoje = iso(new Date()), selIso = iso(d);
  const g = el("div", { cls: "grade-mes" });
  const cabs = el("div", { cls: "cabs" }, ...DIAS_CURTOS.map((n) => el("div", { cls: "cab" }, n)));
  for (const semana of grade(d.getFullYear(), d.getMonth() + 1)) {
    for (const n of semana) {
      if (n === null) {
        g.append(el("div", { cls: "dia vazio" }));
        continue;
      }
      const data = new Date(d.getFullYear(), d.getMonth(), n), chave = iso(data), lista = eventosDo(data);
      const celula = el("div", {
        cls: "dia",
        role: "gridcell",
        tabindex: chave === selIso ? "0" : "-1",
        "data-dia": chave,
        "aria-label": `${n} de ${MESES[d.getMonth()]}, ${lista.length} evento(s)`,
        on: { click: () => { estado.sel = data; desenhar(); } },
      }, el("span", { cls: chave === hoje ? "num hoje" : chave === selIso ? "num sel" : "num" }, String(n)));
      lista.slice(0, MAX_PILULAS).forEach((ev) => celula.append(pilula(ev)));
      if (lista.length > MAX_PILULAS) celula.append(el("div", { cls: "mais" }, `+${lista.length - MAX_PILULAS}`));
      g.append(celula);
    }
  }
  return el("div", { cls: "mes-wrap" }, cabs, g);
}

function vistaSemana() {
  const ini = addDias(estado.sel, -estado.sel.getDay()), hoje = iso(new Date()), selIso = iso(estado.sel);
  const s = el("div", { cls: "semana" });
  for (let i = 0; i < 7; i++) {
    const data = addDias(ini, i), chave = iso(data);
    const lista = eventosDo(data);
    const coluna = el("div", {
      cls: "coluna", role: "gridcell", tabindex: chave === selIso ? "0" : "-1", "data-dia": chave,
      "aria-label": `${DIAS_LONGOS[i]}, ${data.getDate()}, ${lista.length} evento(s)`,
      on: { click: () => { estado.sel = data; desenhar(); } },
    },
      el("div", { cls: "cab-dia" }, el("small", {}, DIAS_CURTOS[i]),
        el("span", { cls: chave === hoje ? "num hoje" : "num" }, String(data.getDate()))));
    lista.forEach((ev) => coluna.append(pilula(ev)));
    s.append(coluna);
  }
  return s;
}

function vistaDia() {
  const lista = eventosDo(estado.sel);
  const dia = el("div", { cls: "dia-lista" });
  const dias = lista.filter((e) => !e.ini), horas = lista.filter((e) => e.ini);
  if (!lista.length) dia.append(el("div", { cls: "vazio-msg" }, "Nenhum evento neste dia."));
  for (const ev of [...dias, ...horas]) {
    const b = el("button", { cls: "linha-ev", type: "button", cor: corDe(ev.agenda) },
      el("span", { cls: "hora" }, ev.ini ? ev.ini : "dia inteiro"),
      el("span", { cls: "tit" }, el("b", {}, ev.titulo), ev.local ? el("small", {}, ev.local) : null));
    b.setAttribute("aria-label", `${ev.titulo}, ${horario(ev)}`);
    b.addEventListener("click", (e) => { e.stopPropagation(); abrirBalao(ev, b); });
    dia.append(b);
  }
  return dia;
}

function cabecalho() {
  const d = estado.sel;
  const marcar = (v) => v === estado.vista;
  return el("header", {},
    el("div", { cls: "tit-mes" },
      el("span", { cls: "mes" }, MESES[d.getMonth()].replace(/^./, (c) => c.toUpperCase())),
      el("span", { cls: "ano" }, String(d.getFullYear()))),
    el("div", { cls: "nav" },
      el("button", { type: "button", "aria-label": "Anterior", on: { click: () => mover(-1) } }, "‹"),
      el("button", { type: "button", on: { click: () => { estado.sel = new Date(); desenhar(); } } }, "Hoje"),
      el("button", { type: "button", "aria-label": "Próximo", on: { click: () => mover(1) } }, "›")),
    el("div", { cls: "seg", role: "group", "aria-label": "Visão" },
      ...[["dia", "Dia"], ["semana", "Semana"], ["mes", "Mês"]].map(([v, n]) =>
        el("button", { type: "button", "aria-pressed": marcar(v) ? "true" : "false", on: { click: () => trocarVista(v) } }, n))));
}

function mover(n) {
  const d = estado.sel;
  estado.sel = estado.vista === "mes" ? addMeses(d, n) : estado.vista === "semana" ? addDias(d, 7 * n) : addDias(d, n);
  desenhar();
}

function trocarVista(v) {
  estado.vista = v;
  localStorage.setItem("agenda.vista", v);
  desenhar();
}

function desenhar(focar = false) {
  fecharBalao();
  const d = estado.sel;
  titulo.replaceChildren(cabecalho());
  corpo.replaceChildren(estado.vista === "semana" ? vistaSemana() : estado.vista === "dia" ? vistaDia() : vistaMes());
  if (focar) corpo.querySelector("[tabindex='0']")?.focus();
  desenharLateral();
}

function desenharLateral() {
  const agendas = estado.dados.agendas || [];
  lateral.replaceChildren(
    el("div", { cls: "lat-tit" }, "Agendas"),
    ...(agendas.length ? agendas.map((a) => {
      const cb = el("input", { type: "checkbox", "aria-label": `Mostrar ${a.nome}`, on: { change: () => {
        if (cb.checked) estado.ocultas.delete(a.id); else estado.ocultas.add(a.id);
        localStorage.setItem("agenda.ocultas", JSON.stringify([...estado.ocultas]));
        desenhar();
      } } });
      cb.checked = !estado.ocultas.has(a.id);
      return el("label", { cls: "agenda" }, cb, el("i", { cls: "bola", cor: corDe(a.id) }), el("span", {}, a.nome));
    }) : [el("div", { cls: "lat-vazio" }, "Nenhuma agenda sincronizada.")]),
    el("button", { cls: "google", type: "button", on: { click: () => invoke("open_file", { path: "https://calendar.google.com" }).catch(() => {}) } }, "Abrir no Google Agenda"),
  );
}

async function carregarDados() {
  try {
    const d = JSON.parse(await invoke("read_data_file", { filename: "eventos.json" }));
    if (Array.isArray(d.eventos)) estado.dados = d;
  } catch {
    // sem arquivo sincronizado: usa o embutido (vazio)
  }
  indexar();
  desenhar();
}

function teclado(e) {
  if (e.key === "Escape") {
    if (!balao.hidden) fecharBalao();
    else widget.hide();
    return;
  }
  if (e.target.tagName === "INPUT") return;
  const passos = { ArrowLeft: [1, 0], ArrowRight: [1, 0], ArrowUp: [7, 0], ArrowDown: [7, 0] };
  const sinal = { ArrowLeft: -1, ArrowUp: -1, ArrowRight: 1, ArrowDown: 1 };
  if (e.key in passos) {
    e.preventDefault();
    estado.sel = addDias(estado.sel, sinal[e.key] * passos[e.key][0]);
    desenhar(true);
  } else if (e.key === "PageUp" || e.key === "PageDown") {
    e.preventDefault();
    mover(e.key === "PageUp" ? -1 : 1);
    desenhar(true);
  } else if (e.key === "Home") {
    estado.sel = new Date();
    desenhar(true);
  }
}

(async () => {
  try {
    app = el("div", { id: "app" });
    lateral = el("aside", { id: "lateral" });
    titulo = el("div", { id: "topo" });
    corpo = el("div", { id: "corpo" });
    balao = el("div", { id: "balao", role: "dialog", "aria-label": "Detalhes do evento", hidden: true });
    app.append(lateral, el("section", { id: "principal" }, titulo, corpo), balao);
    document.body.append(app);
    document.addEventListener("keydown", teclado);
    document.addEventListener("click", () => fecharBalao());
    document.addEventListener("visibilitychange", () => { if (!document.hidden) { estado.sel = new Date(); carregarDados(); } });
    indexar();
    desenhar();

    await widget.init({ autoSizeByContent: app, saveAndRestoreLastRect: false, useThemes: false, hideOnFocusLoss: true, closeOnHide: false });
    await widget.ready();
    carregarDados();
  } catch (e) {
    console.error(e);
  }
})();
