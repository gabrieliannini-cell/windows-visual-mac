const MIN = 60000;
const fmtHora = new Intl.DateTimeFormat("pt-BR", { hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
const fmtDia = new Intl.DateTimeFormat("pt-BR", { weekday: "short", day: "numeric", month: "short" });

// texto -> {atualizado, janelas} ou null (ausente, quebrado ou sem janelas validas)
export function lerLimites(texto) {
  let obj;
  try {
    obj = JSON.parse(texto);
  } catch {
    return null;
  }
  if (!obj || typeof obj !== "object" || !Number.isFinite(obj.atualizado) || !Array.isArray(obj.janelas)) return null;
  const janelas = obj.janelas.filter((j) => j && typeof j === "object" && Number.isFinite(j.usado));
  return janelas.length ? { atualizado: obj.atualizado, janelas } : null;
}

export function corBarra(pct) {
  return pct >= 90 ? "#FF453A" : pct >= 75 ? "#FF9F0A" : "#30D158";
}

export function rotuloJanela(j) {
  if (j.tipo === "session") return "Sessão de 5 horas";
  if (j.tipo === "weekly_all") return "Semana, todos os modelos";
  if (j.tipo === "weekly_scoped") return j.nome ? `Semana, ${j.nome}` : "Semana";
  return "Limite";
}

function dataRenova(j) {
  if (typeof j.renova !== "string") return null;
  const d = new Date(j.renova);
  return isNaN(d) ? null : d;
}

export function textoRenova(iso, agora) {
  if (typeof iso !== "string") return "";
  const d = new Date(iso);
  if (isNaN(d)) return "";
  const amanha = new Date(agora);
  amanha.setDate(amanha.getDate() + 1);
  if (d.toDateString() === agora.toDateString()) return `Renova hoje às ${fmtHora.format(d)}`;
  if (d.toDateString() === amanha.toDateString()) return `Renova amanhã às ${fmtHora.format(d)}`;
  return `Renova ${fmtDia.format(d)}, às ${fmtHora.format(d)}`;
}

// renova ja passou -> 0% e aviso; senao percentual arredondado
export function resumoJanela(j, agora) {
  const renova = dataRenova(j);
  const passou = renova !== null && renova.getTime() <= agora.getTime();
  const pct = passou ? 0 : Math.max(0, Math.round(j.usado));
  return {
    nome: rotuloJanela(j),
    pct,
    cor: corBarra(pct),
    renova: passou ? "Renovou, aguardando atualização" : textoRenova(j.renova, agora),
  };
}

export function rodape(atualizado, agora) {
  const idade = agora.getTime() - atualizado;
  const atrasado = idade > 15 * MIN;
  const min = Math.max(0, Math.floor(idade / MIN));
  const quanto = min < 120 ? `${min} min` : `${Math.floor(min / 60)} h`;
  return { texto: `${atrasado ? "Desatualizado" : "Atualizado"} há ${quanto}`, atrasado };
}
