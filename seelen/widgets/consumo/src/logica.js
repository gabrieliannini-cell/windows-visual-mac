const VELHO = 30000;
const cor = (v, laranja, vermelho) => (v >= vermelho ? "#FF453A" : v >= laranja ? "#FF9F0A" : "#fff");

// texto do consumo.json -> 4 itens; valor ausente ou dado parado ha mais de 30 s vira traco
export function itens(texto, agora) {
  let d;
  try {
    d = JSON.parse(texto);
  } catch {}
  if (!d || !(agora - d.atualizado < VELHO)) d = {};
  const item = (nome, v, un, laranja, vermelho) => {
    if (!Number.isFinite(v)) return { nome, valor: "–", cor: "#fff" };
    const n = Math.round(v);
    return { nome, valor: `${n}${un}`, cor: cor(n, laranja, vermelho) };
  };
  return [item("CPU", d.cpu, "%", 75, 90), item("GPU", d.gpu, "%", 75, 90), item("MEM", d.mem, "%", 75, 90), item("TEMP", d.temp, "°", 80, 95)];
}
