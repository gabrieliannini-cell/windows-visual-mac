import { invoke, SeelenCommand, SeelenEvent, subscribe, Widget } from "@seelen-ui/lib";
import { corBateria, formatarTempo, precisaConfirmarBluetooth, cliqueBluetooth, wifiConectado, JANELA_CONFIRMACAO_MS } from "./logica.js";

// ícones de traço fino (stroke-width 1.5 via CSS)
const ICONES = {
  wifi: '<path d="M2.5 9a14 14 0 0 1 19 0M5.5 12.5a9.5 9.5 0 0 1 13 0M8.8 16a5 5 0 0 1 6.4 0"/><circle cx="12" cy="19.5" r="1"/>',
  bluetooth: '<path d="M7 7.5l10 9-5 4.5V3l5 4.5-10 9"/>',
  antena: '<circle cx="12" cy="12" r="2"/><path d="M7.8 7.8a6 6 0 0 0 0 8.4M16.2 7.8a6 6 0 0 1 0 8.4M4.9 4.9a10 10 0 0 0 0 14.2M19.1 4.9a10 10 0 0 1 0 14.2"/>',
  lua: '<path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/>',
  contraste: '<circle cx="12" cy="12" r="9"/><path d="M12 3a9 9 0 0 1 0 18z" fill="currentColor"/>',
  lampada: '<path d="M9 18h6M10 21h4M12 3a6 6 0 0 0-3.5 10.9c.6.5 1 1.2 1 2.1h5c0-.9.4-1.6 1-2.1A6 6 0 0 0 12 3z"/>',
  sol: '<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/>',
  alto: '<path d="M4 9h3l5-4v14l-5-4H4z"/><path d="M16 8.5a5 5 0 0 1 0 7M18.5 6a8.5 8.5 0 0 1 0 12"/>',
  mudo: '<path d="M4 9h3l5-4v14l-5-4H4z"/><path d="M16 9l5 6M21 9l-5 6"/>',
  play: '<path d="M7 4.5v15l12.5-7.5z"/>',
  pausa: '<path d="M8 5v14M16 5v14"/>',
  anterior: '<path d="M6 5v14M19 5.5L9 12l10 6.5z"/>',
  proxima: '<path d="M18 5v14M5 5.5L15 12 5 18.5z"/>',
  bateria: '<rect x="2" y="7" width="18" height="10" rx="2"/><path d="M22 11v2"/>',
  captura: '<path d="M4 8V6a2 2 0 0 1 2-2h2M16 4h2a2 2 0 0 1 2 2v2M20 16v2a2 2 0 0 1-2 2h-2M8 20H6a2 2 0 0 1-2-2v-2"/><circle cx="12" cy="12" r="3"/>',
  cadeado: '<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/>',
  engrenagem: '<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M5.3 18.7l2.1-2.1M16.6 7.4l2.1-2.1"/>',
  energia: '<path d="M12 3v8M6.3 6.3a8 8 0 1 0 11.4 0"/>',
  bandeja: '<path d="M3 17h18M6 13h12M9 9h6"/>',
};
const svg = (nome) => `<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">${ICONES[nome]}</svg>`;

const MODOS_ENERGIA = {
  BatterySaver: "Economia de energia",
  BetterBattery: "Melhor bateria",
  Balanced: "Equilibrado",
  HighPerformance: "Alto desempenho",
  MaxPerformance: "Desempenho máximo",
  GameMode: "Modo de jogo",
  MixedReality: "Realidade mista",
};

const el = (tag, props = {}, ...filhos) => {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) {
    if (v === undefined || v === null || v === false) continue;
    if (k === "class") e.className = v;
    else if (k === "text") e.textContent = v;
    else if (k === "html") e.innerHTML = v; // só ícones estáticos do próprio widget
    else if (k.startsWith("on")) e.addEventListener(k.slice(2), v);
    else e.setAttribute(k, v === true ? "" : String(v));
  }
  for (const f of filhos) if (f) e.append(f);
  return e;
};

const limitar = (fn, ms) => {
  let ultimo = 0, timer;
  return (...args) => {
    const agora = Date.now();
    clearTimeout(timer);
    const espera = ms - (agora - ultimo);
    if (espera <= 0) {
      ultimo = agora;
      fn(...args);
    } else {
      timer = setTimeout(() => {
        ultimo = Date.now();
        fn(...args);
      }, espera);
    }
  };
};

const tentar = (promessa, reserva) => promessa.catch((e) => {
  console.error(e);
  return reserva;
});

const erro = (e) => console.error(e);

// estado vindo do sistema (só atualizado por eventos ou por respostas de comandos)
const est = {
  radios: [], hotspot: null, monitores: [], escuro: false, luzNoturna: false,
  modoNotif: "All", adaptadores: [], bluetooth: [], baterias: [], modoEnergia: null,
  saidas: [], entradas: [], players: [],
};

const radio = (tipo) => est.radios.find((r) => r.kind === tipo);
const aparelhoBt = () => est.bluetooth.find((d) => d.connected);
const ligadoEm = (tipo) => !!radio(tipo)?.isEnabled;

// refs da interface
const R = {};
let btPendenteEm = null, btTimer = null;

// ---------- ações ----------
async function alternarRadio(tipo) {
  const r = radio(tipo);
  if (!r) return;
  await invoke(SeelenCommand.SetRadioState, { kind: tipo, enabled: !r.isEnabled }).catch(erro);
  r.isEnabled = !r.isEnabled;
  renderConectividade();
}

async function cliqueBluetoothBotao() {
  const r = radio("Bluetooth");
  if (!r) return;
  const ligado = r.isEnabled;
  const precisa = precisaConfirmarBluetooth({
    ligado,
    aparelhoConectado: !!aparelhoBt(),
    outrosRadiosLigados: est.radios.some((x) => x.kind !== "Bluetooth" && x.isEnabled),
  });
  if (ligado && precisa) {
    const acao = cliqueBluetooth(btPendenteEm, Date.now());
    if (acao === "pedir") {
      btPendenteEm = Date.now();
      clearTimeout(btTimer);
      btTimer = setTimeout(() => {
        btPendenteEm = null;
        renderConectividade();
      }, JANELA_CONFIRMACAO_MS);
      renderConectividade();
      return;
    }
    btPendenteEm = null;
    clearTimeout(btTimer);
  }
  await alternarRadio("Bluetooth");
}

async function alternarHotspot() {
  if (!est.hotspot) return;
  const on = est.hotspot.state === "on";
  await invoke(SeelenCommand.SetNetworkHotspotState, { enabled: !on }).catch(erro);
  est.hotspot = { ...est.hotspot, state: on ? "off" : "on" };
  renderConectividade();
}

async function alternarNotif() {
  const ativo = est.modoNotif !== "All";
  const modo = ativo ? "All" : "PriorityOnly";
  await invoke(SeelenCommand.SetNotificationsMode, { mode: modo }).catch(erro);
  est.modoNotif = modo;
  renderTiles();
}

async function alternarEscuro() {
  await invoke(SeelenCommand.SystemSetDarkMode, { enabled: !est.escuro }).catch(erro);
  est.escuro = !est.escuro;
  renderTiles();
}

async function alternarLuzNoturna() {
  await invoke(SeelenCommand.SystemSetNightLightEnabled, { enabled: !est.luzNoturna }).catch(erro);
  est.luzNoturna = !est.luzNoturna;
  renderTiles();
}

const brilhoLimitado = limitar((id, valor) => invoke(SeelenCommand.SetMonitorBrightness, { id, brightness: valor }).catch(erro), 100);
const volumeLimitado = limitar((id, nivel) => invoke(SeelenCommand.SetVolumeLevel, { deviceId: id, sessionId: null, level: nivel }).catch(erro), 100);

function abrir(id) {
  invoke(SeelenCommand.TriggerWidget, { payload: { id } }).catch(erro);
}

// ---------- montagem (estrutura fixa; só os textos e valores mudam) ----------
function linhaConectividade(nome, icone, onCirculo, onTexto) {
  const circulo = el("button", { class: "circ", type: "button", "aria-label": `${nome}: ligar ou desligar`, onclick: onCirculo }, el("span", { html: svg(icone) }));
  const sub = el("small");
  const texto = el("button", { class: "txt", type: "button", "aria-label": `Abrir opções de ${nome}`, onclick: onTexto }, el("b", { text: nome }), sub);
  return { linha: el("div", { class: "linha" }, circulo, texto), circulo, sub, texto };
}

function tile(nome, icone) {
  const sub = el("small");
  const botao = el("button", { class: "tile", type: "button", "aria-pressed": "false", "aria-label": nome },
    el("span", { class: "circ", html: svg(icone) }),
    el("span", { class: "tl" }, el("b", { text: nome }), sub));
  return { botao, sub };
}

function deslizante(nome, onInput) {
  const input = el("input", { type: "range", min: 0, max: 100, step: 1, "aria-label": nome, oninput: (e) => onInput(e.currentTarget) });
  const pct = el("span", { class: "pct" });
  return { wrap: el("div", { class: "desl" }, input, pct), input, pct };
}

function setValorDesl(d, v) {
  d.input.value = v;
  d.input.style.setProperty("--p", `${v}%`);
  d.pct.textContent = `${Math.round(v)}%`;
}

function montar(raiz) {
  R.wifi = linhaConectividade("Wi-Fi", "wifi", () => alternarRadio("WiFi"), () => abrir("@seelen/network-popup"));
  R.bt = linhaConectividade("Bluetooth", "bluetooth", cliqueBluetoothBotao, () => abrir("@seelen/bluetooth-popup"));
  R.hot = linhaConectividade("Ponto de acesso", "antena", alternarHotspot, () => abrir("@seelen/network-popup"));
  R.conect = el("section", { class: "conect", "aria-label": "Conectividade" }, R.wifi.linha, R.bt.linha, R.hot.linha);

  R.dnd = tile("Não perturbe", "lua");
  R.dnd.botao.onclick = alternarNotif;
  R.escuro = tile("Modo escuro", "contraste");
  R.escuro.botao.onclick = alternarEscuro;
  R.luz = tile("Luz noturna", "lampada");
  R.luz.botao.onclick = alternarLuzNoturna;
  R.tiles = el("div", { class: "tiles" }, R.dnd.botao, R.escuro.botao, R.luz.botao);

  R.telaTit = el("h2", { text: "Tela" });
  R.telaLista = el("div", { class: "lista" });
  R.tela = el("section", { class: "mod" }, R.telaTit, R.telaLista);

  R.volDesl = deslizante("Volume", (inp) => {
    const d = R.volAtual;
    if (!d) return;
    setValorDesl(R.volDesl, Number(inp.value));
    volumeLimitado(d.id, Number(inp.value) / 100);
  });
  R.volMudo = el("button", { class: "ic", type: "button", "aria-label": "Silenciar", onclick: () => R.volAtual && invoke(SeelenCommand.MediaToggleMute, { deviceId: R.volAtual.id, sessionId: null }).catch(erro) });
  R.saida = el("select", { "aria-label": "Saída de som", onchange: (e) => invoke(SeelenCommand.MediaSetDefaultDevice, { id: e.currentTarget.value, role: "multimedia" }).catch(erro) });
  R.som = el("section", { class: "mod" }, el("h2", { text: "Som" }), el("div", { class: "linhaSom" }, R.volMudo, R.volDesl.wrap), R.saida);

  R.midiaCapa = el("img", { class: "capa", alt: "" });
  R.midiaTit = el("b", { class: "mt" });
  R.midiaAut = el("small", { class: "ma" });
  R.mAnt = el("button", { class: "ic", type: "button", "aria-label": "Faixa anterior", onclick: () => ctrlMidia(SeelenCommand.MediaPrev) }, el("span", { html: svg("anterior") }));
  R.mPlay = el("button", { class: "ic big", type: "button", "aria-label": "Tocar ou pausar", onclick: () => ctrlMidia(SeelenCommand.MediaTogglePlayPause) }, el("span", { html: svg("play") }));
  R.mProx = el("button", { class: "ic", type: "button", "aria-label": "Próxima faixa", onclick: () => ctrlMidia(SeelenCommand.MediaNext) }, el("span", { html: svg("proxima") }));
  R.midia = el("section", { class: "mod midia", hidden: true },
    el("h2", { text: "Tocando agora" }),
    el("div", { class: "faixa" }, R.midiaCapa, el("div", { class: "txtm" }, R.midiaTit, R.midiaAut)),
    el("div", { class: "ctrl" }, R.mAnt, R.mPlay, R.mProx));

  R.batPct = el("b", { class: "pctBat" });
  R.batBarra = el("div", { class: "barra" }, el("i"));
  R.batTempo = el("small");
  R.batModo = el("small", { class: "modo" });
  R.bat = el("section", { class: "mod bat", hidden: true },
    el("h2", { text: "Bateria" }),
    el("div", { class: "linhaBat" }, el("span", { html: svg("bateria") }), R.batPct),
    R.batBarra, R.batTempo, R.batModo);

  R.rodape = el("footer", { class: "rodape" },
    botaoRodape("bandeja", "Bandeja do sistema", () => abrir("@seelen/system-tray")),
    botaoRodape("captura", "Captura de tela", () => invoke(SeelenCommand.OpenFile, { path: "ms-screenclip:" }).catch(erro)),
    botaoRodape("cadeado", "Bloquear", () => invoke(SeelenCommand.Lock).catch(erro)),
    botaoRodape("engrenagem", "Ajustes", () => invoke(SeelenCommand.OpenFile, { path: "ms-settings:" }).catch(erro)),
    botaoRodape("energia", "Desligar", () => abrir("@seelen/power-menu")));

  R.corpo = el("div", { class: "painel" },
    el("div", { class: "topo" }, R.conect, R.tiles),
    R.tela, R.som, R.midia, R.bat, R.rodape);
  raiz.replaceChildren(R.corpo);
}

function botaoRodape(icone, nome, onclick) {
  return el("button", { class: "ic rod", type: "button", "aria-label": nome, title: nome, onclick }, el("span", { html: svg(icone) }));
}

async function ctrlMidia(comando) {
  const p = est.players.find((x) => x.default) ?? est.players[0];
  if (p) await invoke(comando, { id: p.umid }).catch(erro);
}

// ---------- renderização ----------
function renderConectividade() {
  const wifi = radio("WiFi");
  const conectado = wifiConectado(est.adaptadores);
  R.wifi.circulo.setAttribute("aria-pressed", String(!!wifi?.isEnabled));
  R.wifi.circulo.classList.toggle("on", !!wifi?.isEnabled);
  R.wifi.sub.textContent = !wifi ? "Indisponível" : !wifi.isEnabled ? "Desligado" : conectado ? "Conectado" : "Sem conexão";

  const bt = radio("Bluetooth");
  const apar = aparelhoBt();
  R.bt.circulo.setAttribute("aria-pressed", String(!!bt?.isEnabled));
  R.bt.circulo.classList.toggle("on", !!bt?.isEnabled);
  R.bt.sub.textContent = btPendenteEm ? "Clique de novo para desligar" : !bt ? "Indisponível" : !bt.isEnabled ? "Desligado" : apar ? apar.name : "Ligado";
  R.bt.circulo.setAttribute("aria-label", btPendenteEm ? "Clique de novo para desligar o Bluetooth" : "Bluetooth: ligar ou desligar");

  const h = est.hotspot;
  R.hot.circulo.setAttribute("aria-pressed", String(h?.state === "on"));
  R.hot.circulo.classList.toggle("on", h?.state === "on");
  R.hot.circulo.disabled = !h || h.state === "inTransition";
  R.hot.sub.textContent = !h ? "Indisponível" : h.state === "on" ? `${h.clients} conectado(s)` : "Desligado";
}

function renderTiles() {
  const estado = (b, s, on) => {
    b.setAttribute("aria-pressed", String(on));
    b.classList.toggle("on", on);
    s.textContent = on ? "Ligado" : "Desligado";
  };
  estado(R.dnd.botao, R.dnd.sub, est.modoNotif !== "All");
  estado(R.escuro.botao, R.escuro.sub, est.escuro);
  estado(R.luz.botao, R.luz.sub, est.luzNoturna);
}

function renderTela() {
  const com = est.monitores.filter((m) => m.brightness != null);
  const chave = com.map((m) => m.id).join("|");
  if (R.telaChave !== chave) {
    R.telaChave = chave;
    R.brilhos = new Map();
    R.telaLista.replaceChildren(...com.map((m) => {
      const d = deslizante(`Brilho de ${m.name}`, (inp) => {
        setValorDesl(d, Number(inp.value));
        brilhoLimitado(m.id, Number(inp.value));
      });
      R.brilhos.set(m.id, d);
      d.wrap.prepend(el("span", { class: "rot", text: m.name }));
      return d.wrap;
    }));
  }
  for (const m of com) {
    const d = R.brilhos.get(m.id);
    if (d && document.activeElement !== d.input) setValorDesl(d, m.brightness);
  }
  R.tela.hidden = com.length === 0;
}

function renderSom() {
  const out = est.saidas.find((d) => d.isDefaultMultimedia);
  R.volAtual = out ?? null;
  R.som.hidden = !out;
  if (!out) return;
  if (document.activeElement !== R.volDesl.input) setValorDesl(R.volDesl, Math.round(out.volume * 100));
  R.volMudo.innerHTML = svg(out.muted ? "mudo" : "alto");
  R.volMudo.setAttribute("aria-label", out.muted ? "Ativar som" : "Silenciar");
  const chave = est.saidas.map((d) => d.id + d.name).join("|");
  if (R.saidaChave !== chave) {
    R.saidaChave = chave;
    R.saida.replaceChildren(...est.saidas.map((d) => el("option", { value: d.id, text: d.name, selected: d.id === out.id })));
  }
}

function renderMidia() {
  const p = est.players.find((x) => x.default) ?? est.players[0];
  R.midia.hidden = !p;
  if (!p) return;
  R.midiaTit.textContent = p.title || "Sem título";
  R.midiaAut.textContent = p.author || p.owner?.name || "";
  if (p.thumbnail) R.midiaCapa.src = p.thumbnail; else R.midiaCapa.removeAttribute("src");
  R.midiaCapa.style.visibility = p.thumbnail ? "visible" : "hidden";
  R.mPlay.innerHTML = svg(p.playing ? "pausa" : "play");
  R.mPlay.setAttribute("aria-label", p.playing ? "Pausar" : "Tocar");
  R.mAnt.disabled = !p.availableControls?.previous;
  R.mProx.disabled = !p.availableControls?.next;
}

function renderBateria() {
  const b = est.baterias[0];
  R.bat.hidden = !b;
  if (!b) return;
  const pct = Math.max(0, Math.min(100, Math.round(b.percentage)));
  R.batPct.textContent = `${pct}%`;
  R.batBarra.firstChild.style.width = `${pct}%`;
  R.batBarra.dataset.cor = corBateria(pct);
  const tempo = b.timeToEmpty != null ? `${formatarTempo(b.timeToEmpty)} restantes` : b.timeToFull != null ? `${formatarTempo(b.timeToFull)} até carregar` : "";
  R.batTempo.textContent = tempo;
  R.batModo.textContent = est.modoEnergia ? `Modo de energia: ${MODOS_ENERGIA[est.modoEnergia] ?? est.modoEnergia}` : "";
}

function renderTudo() {
  renderConectividade();
  renderTiles();
  renderTela();
  renderSom();
  renderMidia();
  renderBateria();
}

// ---------- dados e eventos ----------
async function carregar() {
  const [[entradas, saidas], radios, hot, mons, escuro, luz, adap, bt, bats, modo, players, modoNotif] = await Promise.all([
    tentar(invoke(SeelenCommand.GetMediaDevices), [[], []]),
    tentar(invoke(SeelenCommand.GetRadios), []),
    tentar(invoke(SeelenCommand.GetNetworkHotspot), null),
    tentar(invoke(SeelenCommand.SystemGetMonitors), []),
    tentar(invoke(SeelenCommand.SystemGetDarkMode), false),
    tentar(invoke(SeelenCommand.SystemGetNightLightEnabled), false),
    tentar(invoke(SeelenCommand.GetNetworkAdapters), []),
    tentar(invoke(SeelenCommand.GetBluetoothDevices), []),
    tentar(invoke(SeelenCommand.GetBatteries), []),
    tentar(invoke(SeelenCommand.GetPowerMode), null),
    tentar(invoke(SeelenCommand.GetMediaSessions), []),
    tentar(invoke(SeelenCommand.GetNotificationsMode), "All"),
  ]);
  Object.assign(est, {
    entradas, saidas, radios, hotspot: hot, monitores: mons, escuro, luzNoturna: luz,
    adaptadores: adap, bluetooth: bt, baterias: bats, modoEnergia: modo, players, modoNotif,
  });
  renderTudo();
}

async function assinar() {
  await subscribe(SeelenEvent.MediaDevices, ({ payload: [entradas, saidas] }) => {
    Object.assign(est, { entradas, saidas });
    renderSom();
  });
  await subscribe(SeelenEvent.MediaSessions, ({ payload }) => {
    est.players = payload;
    renderMidia();
  });
  await subscribe(SeelenEvent.RadiosChanged, ({ payload }) => {
    est.radios = payload;
    renderConectividade();
  });
  await subscribe(SeelenEvent.NetworkHotspotChanged, ({ payload }) => {
    est.hotspot = payload;
    renderConectividade();
  });
  await subscribe(SeelenEvent.NetworkAdapters, ({ payload }) => {
    est.adaptadores = payload;
    renderConectividade();
  });
  await subscribe(SeelenEvent.BluetoothDevicesChanged, ({ payload }) => {
    est.bluetooth = payload;
    renderConectividade();
  });
  await subscribe(SeelenEvent.SystemMonitorsChanged, ({ payload }) => {
    est.monitores = payload;
    renderTela();
  });
  await subscribe(SeelenEvent.DarkModeChanged, ({ payload }) => {
    est.escuro = payload;
    renderTiles();
  });
  await subscribe(SeelenEvent.NotificationsModeChanged, ({ payload }) => {
    est.modoNotif = payload;
    renderTiles();
  });
  await subscribe(SeelenEvent.BatteriesStatus, ({ payload }) => {
    est.baterias = payload;
    renderBateria();
  });
  await subscribe(SeelenEvent.PowerMode, ({ payload }) => {
    est.modoEnergia = payload;
    renderBateria();
  });
}

(async () => {
  try {
    const w = Widget.getCurrent();
    const raiz = document.getElementById("root");
    montar(raiz);
    await w.init({ autoSizeByContent: raiz });
    await assinar();
    await carregar();
    // ao abrir o popup, relê o estado uma vez (evento de visibilidade, sem polling)
    w.onVisibilityChange((visivel) => {
      if (visivel) carregar().catch(erro);
    });
    await w.ready();
  } catch (e) {
    console.error(e);
  }
})();
