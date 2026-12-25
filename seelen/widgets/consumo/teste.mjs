import assert from "node:assert/strict";
import { itens } from "./src/logica.js";
const t = (d) => itens(JSON.stringify({ atualizado: 1000, ...d }), 2000);
assert.deepEqual(t({ cpu: 97.4, gpu: 12, mem: 75, temp: null }).map((i) => i.valor), ["97%", "12%", "75%", "–"]);
assert.deepEqual(t({ cpu: 90, gpu: 74, mem: 75, temp: 95 }).map((i) => i.cor), ["#FF453A", "#fff", "#FF9F0A", "#FF453A"]);
assert.ok(itens('{"atualizado":1000,"cpu":5}', 31000).every((i) => i.valor === "–")); // parado
assert.ok(itens(null, 0).every((i) => i.valor === "–"));
assert.ok(itens("{quebrado", 0).every((i) => i.valor === "–"));
console.log("ok: todos os checks passaram");
