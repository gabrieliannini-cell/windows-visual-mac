// Funções puras do Visual Mac. Sem imports do GNOME: rodam também no Node (test_logica.mjs).
// Meses e datas seguem Widgets.cs. Mês é 1 a 12.

const MINUTO = 60000;
const BRANCO = '#FFFFFF', LARANJA = '#FF9F0A', VERMELHO = '#FF453A';
const MESES_PT = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'];
const MESES_EN = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
const DIAS_PT = ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb'];
const DIAS_EN = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];

const limita = (v, a, b) => Math.min(b, Math.max(a, v));
const pad = n => String(n).padStart(2, '0');
const hm = d => `${pad(d.getHours())}:${pad(d.getMinutes())}`;
const diaDe = d => new Date(d.getFullYear(), d.getMonth(), d.getDate());
const chaveDia = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;

export function lerJson(texto) {
    try {
        return JSON.parse(texto);
    } catch {
        return null;
    }
}

// Linha "cpu" de /proc/stat: ocioso = idle + iowait.
function contagemCpu(texto) {
    const linha = String(texto ?? '').split('\n').find(l => /^cpu\s/.test(l));
    if (!linha) return null;
    const n = linha.trim().split(/\s+/).slice(1).map(Number);
    if (n.length < 4 || n.some(v => !Number.isFinite(v))) return null;
    return {total: n.reduce((a, b) => a + b, 0), ocioso: n[3] + (n[4] ?? 0)};
}

export function usoCpu(textoAntes, textoAgora) {
    const a = contagemCpu(textoAntes), b = contagemCpu(textoAgora);
    if (!a || !b || b.total - a.total <= 0) return null;
    return limita(100 * (1 - (b.ocioso - a.ocioso) / (b.total - a.total)), 0, 100);
}

export function usoMemoria(texto) {
    const campo = nome => {
        const m = new RegExp(`^${nome}:[ \\t]+(\\d+)`, 'm').exec(String(texto ?? ''));
        return m ? Number(m[1]) : null;
    };
    const total = campo('MemTotal'), disponivel = campo('MemAvailable');
    if (!total || disponivel === null) return null;
    return limita(100 * (1 - disponivel / total), 0, 100);
}

// Branco abaixo de aviso; laranja a partir de aviso; vermelho a partir de critico.
export function cor(valor, aviso, critico) {
    if (valor >= critico) return VERMELHO;
    if (valor >= aviso) return LARANJA;
    return BRANCO;
}

// Semanas de 7 posições, domingo primeiro; null fora do mês.
export function semanasDoMes(ano, mes) {
    const primeiro = new Date(ano, mes - 1, 1).getDay();
    const dias = new Date(ano, mes, 0).getDate();
    const celulas = [...Array(primeiro).fill(null), ...Array.from({length: dias}, (_, i) => i + 1)];
    while (celulas.length % 7) celulas.push(null);
    const semanas = [];
    for (let i = 0; i < celulas.length; i += 7) semanas.push(celulas.slice(i, i + 7));
    return semanas;
}

// "yyyy-MM-dd" + "HH:mm" em Date local; inválido (ex.: 30/02) devolve null.
function data(dia, hora) {
    if (typeof dia !== 'string' || typeof hora !== 'string') return null;
    const m = /^(\d{4})-(\d{2})-(\d{2}) (\d{2}):(\d{2})$/.exec(`${dia} ${hora}`);
    if (!m) return null;
    const [ano, mes, d, h, min] = m.slice(1).map(Number);
    const r = new Date(ano, mes - 1, d, h, min);
    return r.getMonth() === mes - 1 && r.getDate() === d && h < 24 && min < 60 ? r : null;
}

// Eventos do eventos.json (programas/Dados/sincronizar.py), ordenados. Item torto é ignorado.
export function eventosDe(dados) {
    const lista = Array.isArray(dados?.eventos) ? dados.eventos : [];
    const out = [];
    for (const x of lista) {
        if (!x || typeof x !== 'object') continue;
        const diaInteiro = x.ini == null;
        const ini = data(x.dia, diaInteiro ? '00:00' : x.ini);
        if (!ini) continue;
        let fim;
        if (diaInteiro) {
            fim = new Date(ini.getFullYear(), ini.getMonth(), ini.getDate() + 1);
        } else {
            fim = data(x.fim_dia ?? x.dia, x.fim);
            if (!fim || fim < ini) fim = ini;
        }
        out.push({
            titulo: typeof x.titulo === 'string' ? x.titulo : '',
            ini, fim, diaInteiro,
            agenda: typeof x.agenda === 'string' ? x.agenda : null,
        });
    }
    return out.sort((a, b) => a.ini - b.ini);
}

// Até n eventos que ainda não terminaram (ou que são instantâneos e estão no futuro). agora é Date.
export function proximosEventos(dados, agora, n) {
    return eventosDe(dados)
        .filter(e => e.fim > agora || (e.fim.getTime() === e.ini.getTime() && e.ini >= agora))
        .slice(0, n);
}

export function textoHorario(e, agora, pt) {
    const d = diaDe(e.ini), hoje = diaDe(agora);
    const amanha = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() + 1);
    let dia;
    if (d <= hoje) dia = pt ? 'Hoje' : 'Today';
    else if (d.getTime() === amanha.getTime()) dia = pt ? 'Amanhã' : 'Tomorrow';
    else dia = pt ? `${pad(d.getDate())}/${pad(d.getMonth() + 1)}` : `${MESES_EN[d.getMonth()]} ${d.getDate()}`;
    const horas = e.diaInteiro ? (pt ? 'dia inteiro' : 'all day') : `${hm(e.ini)} \u2013 ${hm(e.fim)}`;
    return `${dia}, ${horas}`;
}

// Conjunto "AAAA-MM-DD" dos dias com evento. Término à meia-noite não conta o dia seguinte. Limite de 62 dias.
export function diasComEvento(eventos) {
    const s = new Set();
    for (const e of eventos) {
        const ult = diaDe(e.fim > e.ini ? new Date(e.fim.getTime() - 1) : e.ini);
        let d = diaDe(e.ini);
        for (let k = 0; d <= ult && k < 62; k++, d = new Date(d.getFullYear(), d.getMonth(), d.getDate() + 1)) s.add(chaveDia(d));
    }
    return s;
}

// limites.json -> {atualizado, faixas} ou null. Campos ausentes ou nulos são tolerados.
export function lerLimites(dados) {
    const at = dados?.atualizado;
    if (typeof at !== 'number' || !Array.isArray(dados.janelas)) return null;
    const texto = v => (typeof v === 'string' ? v : null);
    const faixas = dados.janelas
        .filter(j => j && typeof j.usado === 'number')
        .map(j => ({tipo: texto(j.tipo), usado: j.usado, renova: texto(j.renova), nome: texto(j.nome)}));
    return faixas.length ? {atualizado: at, faixas} : null;
}

export function rotulo(f, pt) {
    if (f.tipo === 'session') return pt ? 'Sessão de 5 horas' : '5-hour session';
    if (f.tipo === 'weekly_all') return pt ? 'Semana, todos os modelos' : 'Week, all models';
    if (f.tipo === 'weekly_scoped') return (pt ? 'Semana' : 'Week') + (f.nome ? ', ' + f.nome : '');
    return pt ? 'Limite' : 'Limit';
}

// Percentual e texto de renovação. Se a data já passou: 0% e aviso.
export function resumo(f, agora, pt) {
    let renova = '';
    const d = f.renova ? new Date(f.renova) : null;
    if (d && !isNaN(d)) {
        if (d <= agora) return {pct: 0, renova: pt ? 'Renovou, aguardando atualização' : 'Reset, waiting for update'};
        const h = hm(d), dd = diaDe(d), hoje = diaDe(agora);
        const amanha = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() + 1);
        if (dd.getTime() === hoje.getTime()) renova = (pt ? 'Renova hoje às ' : 'Resets today at ') + h;
        else if (dd.getTime() === amanha.getTime()) renova = (pt ? 'Renova amanhã às ' : 'Resets tomorrow at ') + h;
        else if (pt) renova = `Renova ${DIAS_PT[d.getDay()]}., ${d.getDate()} de ${MESES_PT[d.getMonth()]}., às ${h}`;
        else renova = `Resets ${DIAS_EN[d.getDay()]}, ${MESES_EN[d.getMonth()]} ${d.getDate()} at ${h}`;
    }
    return {pct: limita(Math.round(f.usado), 0, 9999), renova};
}

// Rodapé do limites.json. Depois de 15 min sem atualizar, vira "Desatualizado".
export function rodape(atualizado, agoraMs, pt) {
    const idade = agoraMs - atualizado;
    const atrasado = idade > 15 * MINUTO;
    const min = Math.max(0, Math.floor(idade / MINUTO));
    const q = min < 120 ? `${min} min` : `${Math.floor(min / 60)} h`;
    const texto = pt
        ? `${atrasado ? 'Desatualizado' : 'Atualizado'} há ${q}`
        : `${atrasado ? 'Outdated, updated ' : 'Updated '}${q} ago`;
    return {texto, atrasado};
}

const suave = q => q * q * (3 - 2 * q);

// Gênio. p: 0 = normal, 1 = tudo no ícone. (x,y) em coordenadas locais da janela (L x A).
// alvo {x, y, w, h} é o ícone nas mesmas coordenadas. As bordas de baixo se encolhem primeiro (fase X);
// a janela escorre para o ícone (fase Y), com atraso maior no topo. p=0 é exato; p=1 cai dentro do alvo.
export function deforma(p, x, y, L, A, alvo) {
    const t = limita(p, 0, 1);
    const u = A > 0 ? limita(y / A, 0, 1) : 0;
    const v = L > 0 ? limita(x / L, 0, 1) : 0;
    const f1 = suave(limita((t - 0.3 * (1 - u)) / 0.5, 0, 1));
    const f2 = suave(limita((t - 0.4 * (1 - u)) / 0.6, 0, 1));
    const dx = alvo.x + alvo.w * v, dy = alvo.y + alvo.h / 2;
    return [x * (1 - f1) + dx * f1, y * (1 - f2) + dy * f2];
}

// ajustes.txt: linhas chave=valor. Padrão true; "nao" desliga.
export function lerAjustes(texto) {
    const r = {widgets: true, genio: true};
    for (const linha of String(texto ?? '').split('\n')) {
        const i = linha.indexOf('=');
        if (i < 0) continue;
        const chave = linha.slice(0, i).trim();
        if ((chave === 'widgets' || chave === 'genio') && linha.slice(i + 1).trim().toLowerCase() === 'nao') r[chave] = false;
    }
    return r;
}
