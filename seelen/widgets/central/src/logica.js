// Funções puras da Central de Controle. Sem DOM e sem API: testadas em ../test.mjs.

export const JANELA_CONFIRMACAO_MS = 3000;

// Bateria: >=70 verde, 40-69 amarelo, 20-39 laranja, <20 vermelho.
export function corBateria(pct) {
  if (pct >= 70) return "verde";
  if (pct >= 40) return "amarelo";
  if (pct >= 20) return "laranja";
  return "vermelho";
}

// Tempo em segundos (Battery.timeToEmpty/timeToFull = Time do uom, base SI = segundos).
export function formatarTempo(segundos) {
  if (segundos == null || !Number.isFinite(segundos) || segundos <= 0) return "";
  if (segundos < 60) return "menos de 1 min";
  const min = Math.round(segundos / 60);
  const h = Math.floor(min / 60);
  const m = min % 60;
  if (h === 0) return `${m} min`;
  return m === 0 ? `${h} h` : `${h} h ${m} min`;
}

// Desligar o Bluetooth com aparelho conectado, ou sem outros rádios ligados, derruba mouse/fone:
// nesses casos pede um segundo clique em 3 s.
export function precisaConfirmarBluetooth({ ligado, aparelhoConectado, outrosRadiosLigados }) {
  return ligado && (aparelhoConectado || !outrosRadiosLigados);
}

// Clique no botão do Bluetooth quando a confirmação é necessária.
// pendenteEm: instante (ms) do primeiro clique, ou null. Retorna 'desligar' ou 'pedir'.
export function cliqueBluetooth(pendenteEm, agora) {
  return pendenteEm != null && agora - pendenteEm <= JANELA_CONFIRMACAO_MS ? "desligar" : "pedir";
}

// Wi-Fi conectado: adaptador físico sem fio com status 'up'.
export function wifiConectado(adaptadores) {
  return adaptadores.some(
    (a) => a.isPhysical && a.status === "up" && /wi-?fi|802\.11|wireless|wlan/i.test(`${a.type} ${a.name} ${a.description}`),
  );
}
