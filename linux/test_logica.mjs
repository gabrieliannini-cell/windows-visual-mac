// Testes de extensao/logica.js (só Node). Uso: node linux/test_logica.mjs
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';

const aqui = dirname(fileURLToPath(import.meta.url));
const fonte = readFileSync(join(aqui, 'extensao', 'logica.js'), 'utf8');
const L = await import('data:text/javascript;base64,' + Buffer.from(fonte).toString('base64'));
const {usoCpu, usoMemoria, cor, semanasDoMes, eventosDe, proximosEventos, textoHorario, diasComEvento,
    lerJson, lerLimites, rotulo, resumo, rodape, deforma, lerAjustes} = L;

const perto = (a, b) => assert.ok(Math.abs(a - b) < 1e-9, `${a} != ${b}`);
const MIN = 60000;

// usoCpu: ocioso = idle + iowait; null sem avanço
const cpuA = 'cpu  100 0 100 800 0 0 0 0\ncpu0 1 1 1 1\n';
const cpuB = 'cpu  150 0 150 900 50 0 0 0\ncpu0 1 1 1 1\n';
perto(usoCpu(cpuA, cpuB), 40);
assert.equal(usoCpu(cpuA, cpuA), null);
assert.equal(usoCpu(null, cpuB), null);
assert.equal(usoCpu('lixo', 'lixo'), null);

// usoMemoria: 100 * (1 - MemAvailable / MemTotal)
perto(usoMemoria('MemTotal:       1000 kB\nMemFree: 1 kB\nMemAvailable:    250 kB\n'), 75);
assert.equal(usoMemoria('MemTotal: 0 kB\nMemAvailable: 0 kB'), null);
assert.equal(usoMemoria('lixo'), null);
assert.equal(usoMemoria(null), null);

// cor: limiares de Widgets.cs (>= aviso laranja, >= critico vermelho)
assert.equal(cor(74, 75, 90), '#FFFFFF');
assert.equal(cor(75, 75, 90), '#FF9F0A');
assert.equal(cor(89.9, 75, 90), '#FF9F0A');
assert.equal(cor(90, 75, 90), '#FF453A');
assert.equal(cor(80, 80, 95), '#FF9F0A');
assert.equal(cor(95, 80, 95), '#FF453A');
assert.equal(cor(null, 75, 90), '#FFFFFF');
assert.equal(cor(undefined, 75, 90), '#FFFFFF');

// semanasDoMes: domingo primeiro, null fora do mês
const dez = semanasDoMes(2026, 12);
assert.equal(dez.length, 5);
assert.ok(dez.every(s => s.length === 7));
assert.deepEqual(dez[0], [null, null, 1, 2, 3, 4, 5]);
assert.equal(dez[4][4], 31);
assert.equal(dez[4][5], null);
assert.ok(semanasDoMes(2028, 2).flat().includes(29));
assert.equal(semanasDoMes(2026, 2).flat().filter(d => d !== null).length, 28);

// eventos: mesmas regras de Widgets.cs (varios dias, dia inteiro, passado fora, item torto ignorado)
const dados = {eventos: [
    {dia: '2026-12-30', ini: '19:00', fim: '20:00', titulo: 'b'},
    {dia: '2026-12-29', ini: '22:00', fim: '00:00', fim_dia: '2026-12-31', titulo: 'varios'},
    {dia: '2026-12-30', ini: null, fim: null, titulo: 'inteiro'},
    {dia: '2026-12-30', ini: '08:00', fim: '09:00', titulo: 'passou'},
    {dia: 'x'}, 5, null,
]};
const agora = new Date(2026, 11, 30, 18, 42);
assert.equal(eventosDe(dados).length, 4);
const prox = proximosEventos(dados, agora, 3);
assert.deepEqual(prox.map(e => e.titulo), ['varios', 'inteiro', 'b']);
assert.equal(textoHorario(prox[0], agora, true), 'Hoje, 22:00 \u2013 00:00');
assert.equal(textoHorario(prox[1], agora, true), 'Hoje, dia inteiro');
assert.equal(textoHorario(prox[2], agora, false), 'Today, 19:00 \u2013 20:00');
assert.deepEqual([...diasComEvento(eventosDe(dados))].sort(), ['2026-12-29', '2026-12-30']);

// virada de ano
const virada = new Date(2026, 11, 31, 23, 30);
const anoNovo = {eventos: [
    {dia: '2027-01-01', ini: '09:00', fim: '10:00', titulo: 'ano'},
    {dia: '2027-01-05', ini: '10:00', fim: '11:00', titulo: 'depois'},
]};
const pa = proximosEventos(anoNovo, virada, 3);
assert.equal(textoHorario(pa[0], virada, true), 'Amanhã, 09:00 \u2013 10:00');
assert.equal(textoHorario(pa[0], virada, false), 'Tomorrow, 09:00 \u2013 10:00');
assert.equal(textoHorario(pa[1], virada, true), '05/01, 10:00 \u2013 11:00');
assert.equal(textoHorario(pa[1], virada, false), 'Jan 5, 10:00 \u2013 11:00');
assert.deepEqual([...diasComEvento(eventosDe({eventos: [{dia: '2026-12-31', ini: '22:00', fim: '23:00', fim_dia: '2027-01-01'}]}))].sort(),
    ['2026-12-31', '2027-01-01']);

// dados null ou inválidos
assert.deepEqual(eventosDe(null), []);
assert.deepEqual(proximosEventos(null, agora, 3), []);
assert.equal(lerLimites(null), null);
assert.equal(lerLimites({atualizado: 'x', janelas: []}), null);
assert.equal(lerLimites({atualizado: 1}), null);
assert.equal(lerJson('{lixo'), null);
assert.equal(lerJson('{"a":1}').a, 1);

// limites: rótulo, renovação de hoje, vencida, amanhã e 5 de janeiro
const lim = lerLimites({atualizado: 1000, janelas: [
    {tipo: 'session', usado: 33.6, renova: '2026-12-30T22:00:00'},
    {usado: 'x'},
    {tipo: 'weekly_all', usado: 7, renova: '2027-01-05T06:00:00'},
]});
assert.equal(lim.faixas.length, 2);
assert.deepEqual(resumo(lim.faixas[0], agora, true), {pct: 34, renova: 'Renova hoje às 22:00'});
assert.deepEqual(resumo(lim.faixas[0], new Date(2026, 11, 30, 23, 0), true), {pct: 0, renova: 'Renovou, aguardando atualização'});
assert.deepEqual(resumo(lim.faixas[1], virada, true), {pct: 7, renova: 'Renova ter., 5 de jan., às 06:00'});
assert.deepEqual(resumo(lim.faixas[1], virada, false), {pct: 7, renova: 'Resets Tue, Jan 5 at 06:00'});
assert.equal(resumo({usado: 40, renova: '2027-01-01T06:00:00'}, virada, true).renova, 'Renova amanhã às 06:00');
assert.equal(rotulo({tipo: 'session'}, true), 'Sessão de 5 horas');
assert.equal(rotulo({tipo: 'weekly_all'}, false), 'Week, all models');
assert.equal(rotulo({tipo: 'weekly_scoped', nome: 'Opus'}, false), 'Week, Opus');
assert.equal(rotulo({tipo: 'weekly_scoped'}, true), 'Semana');
assert.equal(rotulo({}, false), 'Limit');

// rodapé: 15 min ainda vale; depois disso, desatualizado
assert.deepEqual(rodape(0, 15 * MIN, true), {texto: 'Atualizado há 15 min', atrasado: false});
assert.deepEqual(rodape(0, 15 * MIN + 1, true), {texto: 'Desatualizado há 15 min', atrasado: true});
assert.deepEqual(rodape(0, 180 * MIN, false), {texto: 'Outdated, updated 3 h ago', atrasado: true});

// deforma: p=0 exato, p=1 dentro do alvo, monotônica, sem NaN nos extremos
const alvo = {x: 400, y: 900, w: 60, h: 40};
const pontos = [[0, 0], [300, 0], [0, 200], [300, 200], [150, 100], [10, 190]];
const monotona = v => v.every((q, i) => i === 0 || q >= v[i - 1] - 1e-9) || v.every((q, i) => i === 0 || q <= v[i - 1] + 1e-9);
for (const [x, y] of pontos) {
    assert.deepEqual(deforma(0, x, y, 300, 200, alvo), [x, y]);
    const [a, b] = deforma(1, x, y, 300, 200, alvo);
    assert.ok(a >= alvo.x && a <= alvo.x + alvo.w && b >= alvo.y && b <= alvo.y + alvo.h, `fora do alvo: ${a},${b}`);
    const xs = [], ys = [];
    for (let i = 0; i <= 100; i++) {
        const [px, py] = deforma(i / 100, x, y, 300, 200, alvo);
        xs.push(px); ys.push(py);
    }
    assert.ok(monotona(xs) && monotona(ys), `não monotônica em ${x},${y}`);
}
for (const p of [-1, 0, 0.5, 1, 2]) {
    for (const [L, A] of [[0, 0], [0, 200], [300, 0], [300, 200]]) {
        for (const al of [{x: 0, y: 0, w: 0, h: 0}, alvo]) {
            for (const [x, y] of [[0, 0], [L, A], [L / 2, A / 2]]) {
                const [a, b] = deforma(p, x, y, L, A, al);
                assert.ok(Number.isFinite(a) && Number.isFinite(b), `NaN em p=${p} L=${L} A=${A}`);
            }
        }
    }
}

// ajustes.txt
assert.deepEqual(lerAjustes(null), {widgets: true, genio: true});
assert.deepEqual(lerAjustes('widgets=nao\ngenio=sim'), {widgets: false, genio: true});
assert.deepEqual(lerAjustes('genio = nao\r\n'), {widgets: true, genio: false});
assert.deepEqual(lerAjustes('toString=nao'), {widgets: true, genio: true});

console.log('test_logica: OK');
