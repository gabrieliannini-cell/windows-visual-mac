import assert from "node:assert/strict";
import { lerLimites, corBarra, resumoJanela, textoRenova, rodape } from "./src/logica.js";

const iso = (...a) => new Date(...a).toISOString();
const agora = new Date(2026, 11, 24, 12, 0); // quinta, 24/12/2026, 12:00 local
const J = (usado, renova = null, tipo = "session") => ({ tipo, usado, renova });

// cores nos limites
assert.equal(corBarra(74), "#30D158");
assert.equal(corBarra(75), "#FF9F0A");
assert.equal(corBarra(89), "#FF9F0A");
assert.equal(corBarra(90), "#FF453A");
assert.equal(resumoJanela(J(74.4), agora).cor, "#30D158");
assert.equal(resumoJanela(J(74.6), agora).pct, 75); // arredonda antes de pintar
assert.equal(resumoJanela(J(89.6), agora).cor, "#FF453A");

// renova no passado -> 0% e aviso
const passado = resumoJanela(J(80, iso(2026, 11, 24, 11, 0)), agora);
assert.equal(passado.pct, 0);
assert.equal(passado.renova, "Renovou, aguardando atualização");

// hoje / amanha / outro dia
assert.equal(textoRenova(iso(2026, 11, 24, 17, 50), agora), "Renova hoje às 17:50");
assert.equal(textoRenova(iso(2026, 11, 25, 6, 0), agora), "Renova amanhã às 06:00");
assert.equal(textoRenova(iso(2026, 11, 29, 6, 0), agora), "Renova ter., 29 de dez., às 06:00");

// renova nulo ou invalido
assert.equal(resumoJanela(J(3), agora).renova, "");
assert.equal(resumoJanela(J(3, "lixo"), agora).renova, "");

// dado ausente ou quebrado
assert.equal(lerLimites(undefined), null);
assert.equal(lerLimites("{nao json"), null);
assert.equal(lerLimites('{"atualizado":1,"janelas":[]}'), null);
assert.equal(lerLimites('{"atualizado":"x","janelas":[{"usado":1}]}'), null);
assert.equal(lerLimites('{"atualizado":1,"janelas":[{"tipo":"session"}]}'), null);
const ok = lerLimites('{"atualizado":1798130000000,"janelas":[{"tipo":"session","usado":6.2,"renova":null}]}');
assert.equal(ok.janelas.length, 1);

// idade do dado: 14 (ok) e 16 (desatualizado)
const base = 1798130000000;
const r14 = rodape(base, new Date(base + 14 * 60000));
assert.deepEqual(r14, { texto: "Atualizado há 14 min", atrasado: false });
const r16 = rodape(base, new Date(base + 16 * 60000));
assert.deepEqual(r16, { texto: "Desatualizado há 16 min", atrasado: true });

assert.equal(rodape(0, new Date(900 * 60000)).texto, "Desatualizado há 15 h");
console.log("ok: todos os checks passaram");
