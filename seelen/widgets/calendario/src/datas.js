// mes: 1 a 12 (humano). Retorna semanas de 7 posições, domingo primeiro, null nos vazios.
export function grade(ano, mes) {
  const primeiro = new Date(ano, mes - 1, 1).getDay();
  const dias = new Date(ano, mes, 0).getDate();
  const celulas = [];
  for (let i = 0; i < primeiro; i++) celulas.push(null);
  for (let d = 1; d <= dias; d++) celulas.push(d);
  while (celulas.length % 7) celulas.push(null);
  const semanas = [];
  for (let i = 0; i < celulas.length; i += 7) semanas.push(celulas.slice(i, i + 7));
  return semanas;
}

// próximos n eventos ainda não terminados, a partir de "agora" (hora local)
export function proximos(dias, agora, n) {
  const dois = (v) => String(v).padStart(2, "0");
  const iso = (d) => `${d.getFullYear()}-${dois(d.getMonth() + 1)}-${dois(d.getDate())}`;
  const hoje = iso(agora), amanha = iso(new Date(agora.getFullYear(), agora.getMonth(), agora.getDate() + 1)), hm = `${dois(agora.getHours())}:${dois(agora.getMinutes())}`;
  const nome = (k) => k === hoje ? "Hoje" : k === amanha ? "Amanhã" : k.slice(8) + "/" + k.slice(5, 7);
  return Object.keys(dias).sort().filter((k) => k >= hoje)
    .flatMap((k) => dias[k].filter(([, fim]) => k > hoje || !fim || fim > hm).map(([ini, fim, titulo]) => ({ quando: nome(k), ini, fim, titulo }))).slice(0, n);
}
