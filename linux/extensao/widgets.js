// Widgets na área de trabalho: calendário, consumo e limites do Claude.
// Tamanhos em px do CSS (o St escala sozinho). Posições e larguras em código multiplicam pela escala do tema.
import Clutter from 'gi://Clutter';
import GLib from 'gi://GLib';
import Gio from 'gi://Gio';
import Pango from 'gi://Pango';
import Shell from 'gi://Shell';
import St from 'gi://St';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import {cor, diasComEvento, eventosDe, lerJson, lerLimites, proximosEventos, resumo, rodape, rotulo,
    semanasDoMes, textoHorario, usoCpu, usoMemoria} from './logica.js';

const PASTA = GLib.build_filenamev([GLib.get_user_data_dir(), 'visual-mac']);
const DADOS = GLib.build_filenamev([PASTA, 'dados']);
const POSICOES = GLib.build_filenamev([PASTA, 'posicoes.json']);
const PT = (GLib.get_language_names()[0] ?? '').startsWith('pt');
const LOCALE = PT ? 'pt-BR' : 'en-US';
const AZUL = '#0A84FF';
const SENSORES_TEMP = ['coretemp', 'k10temp', 'zenpower'];
const TIPOS_TEMP = ['x86_pkg_temp', 'cpu-thermal'];

const pad = n => String(n).padStart(2, '0');
const hm = d => `${pad(d.getHours())}:${pad(d.getMinutes())}`;
const label = (texto, classe) => new St.Label({text: texto, style_class: classe});
const separador = () => new St.Widget({style_class: 'vm-separador', x_expand: true});
const tamanho = ator => [ator.get_preferred_width(-1)[1], ator.get_preferred_height(-1)[1]];

function lerArq(caminho) {
    try {
        const [ok, bytes] = GLib.file_get_contents(caminho);
        return ok ? new TextDecoder().decode(bytes) : null;
    } catch (e) {
        return null;
    }
}

function listar(pasta) {
    const nomes = [];
    try {
        const dir = GLib.Dir.open(pasta, 0);
        for (let n = dir.read_name(); n !== null; n = dir.read_name()) nomes.push(n);
    } catch (e) {}
    return nomes;
}

function numero(texto) {
    const v = parseFloat(texto);
    return Number.isFinite(v) ? v : null;
}

// Caminhos dos sensores, descobertos uma vez ao ligar.
function acharTemp() {
    for (const d of listar('/sys/class/hwmon').filter(n => n.startsWith('hwmon'))) {
        if (SENSORES_TEMP.includes(lerArq(`/sys/class/hwmon/${d}/name`)?.trim())) return `/sys/class/hwmon/${d}/temp1_input`;
    }
    for (const z of listar('/sys/class/thermal').filter(n => n.startsWith('thermal_zone'))) {
        if (TIPOS_TEMP.includes(lerArq(`/sys/class/thermal/${z}/type`)?.trim())) return `/sys/class/thermal/${z}/temp`;
    }
    return null;
}

function acharGpu() {
    for (const c of listar('/sys/class/drm').filter(n => /^card\d+$/.test(n))) {
        const caminho = `/sys/class/drm/${c}/device/gpu_busy_percent`;
        if (numero(lerArq(caminho)) !== null) return caminho;
    }
    return null;
}

// Um cartão arrastável. Arrastar com o botão esquerdo move; clique (menos de 6 px) chama aoClicar.
class Cartao {
    constructor(nome, classes, aoClicar, aoMover) {
        this.nome = nome;
        this.ator = new St.BoxLayout({vertical: true, style_class: classes, reactive: true});
        this._aoClicar = aoClicar;
        this._aoMover = aoMover;
        this._arrasto = null;
        this._captura = null;
        this.ator.connect('button-press-event', (a, e) => this._aperta(e));
    }

    trocar(conteudo) {
        this.ator.destroy_all_children();
        this.ator.add_child(conteudo);
    }

    get arrastando() {
        return this._arrasto?.movido ?? false;
    }

    destruir() {
        if (this._captura) global.stage.disconnect(this._captura);
        this._captura = null;
        this.ator.destroy();
    }

    _aperta(e) {
        if (e.get_button() !== 1) return Clutter.EVENT_PROPAGATE;
        if (this._captura) global.stage.disconnect(this._captura); // o soltar anterior se perdeu
        const [x, y] = e.get_coords();
        this._arrasto = {x, y, ax: this.ator.x, ay: this.ator.y, movido: false};
        this._captura = global.stage.connect('captured-event', (s, ev) => this._evento(ev));
        return Clutter.EVENT_STOP;
    }

    _evento(ev) {
        const tipo = ev.type();
        if (tipo !== Clutter.EventType.MOTION && tipo !== Clutter.EventType.BUTTON_RELEASE) return Clutter.EVENT_PROPAGATE;
        const [x, y] = ev.get_coords(), a = this._arrasto;
        if (tipo === Clutter.EventType.MOTION) {
            if (!a.movido && Math.hypot(x - a.x, y - a.y) < 6) return Clutter.EVENT_STOP;
            a.movido = true;
            this.ator.set_position(a.ax + x - a.x, a.ay + y - a.y);
            return Clutter.EVENT_STOP;
        }
        global.stage.disconnect(this._captura);
        this._captura = null;
        this._arrasto = null;
        if (a.movido) this._aoMover?.(this);
        else this._aoClicar?.();
        return Clutter.EVENT_STOP;
    }
}

export class Widgets {
    constructor() {
        this._vivo = true;
        this._timers = [];
        this._sinais = [];
        this._cancel = new Gio.Cancellable();

        this._temp = acharTemp();
        this._gpu = acharGpu();
        this._cpuAnt = null;
        this._chaveConsumo = null;
        this._dEventos = null;
        this._cores = {};
        this._limitesPresente = false;
        this._limites = null;
        this._salvo = lerJson(lerArq(POSICOES)) ?? {};

        this._cCal = new Cartao('calendario', 'vm-cartao', () => this._abreAgenda(), c => this._mudou(c));
        this._cCon = new Cartao('consumo', 'vm-cartao vm-compacto', null, c => this._mudou(c));
        this._cLim = new Cartao('limites', 'vm-cartao', null, c => this._mudou(c));
        for (const c of [this._cCal, this._cCon, this._cLim]) Main.layoutManager._backgroundGroup.add_child(c.ator);

        this._sinal(Main.layoutManager, 'monitors-changed', () => this._posiciona());
        this._desenhaCalendario();
        this._desenhaLimites();
        this._atualizaConsumo();
        this._carrega();
        this._repete(3000, () => {
            this._atualizaConsumo();
            if (new Date().getMinutes() !== this._minuto) this._desenhaCalendario();
        });
        this._repete(30000, () => this._carrega());
    }

    destruir() {
        this._vivo = false;
        this._cancel.cancel();
        for (const id of this._timers) GLib.source_remove(id);
        for (const [obj, id] of this._sinais) obj.disconnect(id);
        this._timers = [];
        this._sinais = [];
        for (const c of [this._cCal, this._cCon, this._cLim]) c.destruir();
    }

    _seguro(fn) {
        try {
            fn();
        } catch (e) {
            console.error(`Visual Mac: ${e.message}`);
        }
    }

    _sinal(obj, nome, fn) {
        this._sinais.push([obj, obj.connect(nome, fn)]);
    }

    _repete(ms, fn) {
        this._timers.push(GLib.timeout_add(GLib.PRIORITY_DEFAULT, ms, () => {
            this._seguro(fn);
            return GLib.SOURCE_CONTINUE;
        }));
    }

    _escala() {
        return St.ThemeContext.get_for_stage(global.stage).scale_factor;
    }

    // Lê o arquivo assíncrono. Ausente ou ilegível chega como null.
    _lerDados(nome, depois) {
        Gio.File.new_for_path(GLib.build_filenamev([DADOS, nome])).load_contents_async(this._cancel, (f, r) => {
            let texto = null;
            try {
                const [ok, bytes] = f.load_contents_finish(r);
                if (ok) texto = new TextDecoder().decode(bytes);
            } catch (e) {}
            if (this._vivo) this._seguro(() => depois(texto));
        });
    }

    _carrega() {
        this._lerDados('eventos.json', t => {
            const d = lerJson(t);
            this._dEventos = d;
            this._cores = {};
            for (const a of Array.isArray(d?.agendas) ? d.agendas : []) if (a) this._cores[a.id] = a.cor;
            this._desenhaCalendario();
        });
        this._lerDados('limites.json', t => {
            this._limitesPresente = t !== null;
            this._limites = lerLimites(lerJson(t));
            this._desenhaLimites();
        });
    }

    _abreAgenda() {
        const app = Shell.AppSystem.get_default().lookup_app('org.gnome.Calendar.desktop');
        if (app) app.activate();
        else Gio.AppInfo.launch_default_for_uri('https://calendar.google.com', null);
    }

    _desenhaCalendario() {
        this._minuto = new Date().getMinutes();
        const n = new Date(), ano = n.getFullYear(), mes = n.getMonth() + 1;
        const marcados = diasComEvento(eventosDe(this._dEventos));
        const caixa = new St.BoxLayout({vertical: true});
        caixa.add_child(label(hm(n), 'vm-hora'));
        caixa.add_child(label(n.toLocaleDateString(LOCALE, {weekday: 'long', day: 'numeric', month: 'long'}), 'vm-data'));
        caixa.add_child(label(n.toLocaleDateString(LOCALE, {month: 'long'}).toUpperCase(), 'vm-mes'));

        const cab = new St.BoxLayout({style_class: 'vm-linha'});
        for (let i = 0; i < 7; i++) {
            const nome = new Intl.DateTimeFormat(LOCALE, {weekday: 'long'}).format(new Date(2024, 0, 7 + i));
            cab.add_child(label(nome[0].toUpperCase(), 'vm-cab'));
        }
        caixa.add_child(cab);

        for (const semana of semanasDoMes(ano, mes)) {
            const linha = new St.BoxLayout({style_class: 'vm-linha'});
            for (const dia of semana) {
                const celula = new St.BoxLayout({vertical: true, style_class: 'vm-celula'});
                const hoje = dia === n.getDate();
                const num = label(dia === null ? '\u00A0' : String(dia), hoje ? 'vm-dia vm-hoje' : 'vm-dia');
                num.x_align = Clutter.ActorAlign.CENTER;
                celula.add_child(num);
                const tem = dia !== null && marcados.has(`${ano}-${pad(mes)}-${pad(dia)}`);
                celula.add_child(new St.Widget({style_class: 'vm-ponto', opacity: tem ? 255 : 0, x_align: Clutter.ActorAlign.CENTER}));
                linha.add_child(celula);
            }
            caixa.add_child(linha);
        }

        const prox = proximosEventos(this._dEventos, n, 3);
        if (prox.length) caixa.add_child(separador());
        for (const e of prox) {
            const linha = new St.BoxLayout({x_expand: true, style_class: 'vm-evento'});
            const barra = new St.Widget({style_class: 'vm-barra'});
            barra.set_style(`background-color: ${this._cores[e.agenda] ?? AZUL};`);
            const textos = new St.BoxLayout({vertical: true, x_expand: true});
            const titulo = label(e.titulo.replace(/\n/g, ' '), 'vm-evento-titulo');
            titulo.x_expand = true;
            titulo.clutter_text.set_ellipsize(Pango.EllipsizeMode.END);
            textos.add_child(titulo);
            textos.add_child(label(textoHorario(e, n, PT), 'vm-evento-quando'));
            linha.add_child(barra);
            linha.add_child(textos);
            caixa.add_child(linha);
        }
        this._cCal.trocar(caixa);
        this._posiciona();
    }

    _desenhaLimites() {
        this._cLim.ator.visible = this._limitesPresente;
        if (!this._limitesPresente) return;
        const agora = new Date(), l = this._limites;
        const caixa = new St.BoxLayout({vertical: true});
        caixa.add_child(label(PT ? 'LIMITES DO CLAUDE' : 'CLAUDE LIMITS', 'vm-titulo'));
        if (!l) caixa.add_child(label(PT ? 'Aguardando dados do Claude' : 'Waiting for Claude data', 'vm-renova'));
        for (const f of l?.faixas ?? []) {
            const r = resumo(f, agora, PT);
            caixa.add_child(label(rotulo(f, PT), 'vm-faixa'));
            const linha = new St.BoxLayout({y_align: Clutter.ActorAlign.END});
            linha.add_child(label(`${r.pct}%`, 'vm-pct'));
            const usado = label(PT ? 'usado' : 'used', 'vm-usado');
            usado.y_align = Clutter.ActorAlign.END;
            linha.add_child(usado);
            caixa.add_child(linha);
            caixa.add_child(this._trilho(r.pct));
            caixa.add_child(label(r.renova, 'vm-renova'));
        }
        if (l) {
            caixa.add_child(separador());
            const rod = rodape(l.atualizado, agora.getTime(), PT);
            caixa.add_child(label(rod.texto, rod.atrasado ? 'vm-rodape vm-atrasado' : 'vm-rodape'));
        }
        this._cLim.trocar(caixa);
        this._posiciona();
    }

    _trilho(pct) {
        const trilho = new St.BoxLayout({style_class: 'vm-trilho'});
        if (pct > 0) {
            const classe = pct >= 90 ? 'vm-vermelho' : pct >= 75 ? 'vm-laranja' : 'vm-verde';
            const barra = new St.Widget({style_class: `vm-barra-uso ${classe}`});
            barra.set_width(Math.round(260 * Math.min(pct, 100) / 100 * this._escala()));
            trilho.add_child(barra);
        }
        return trilho;
    }

    _atualizaConsumo() {
        const cpuTxt = lerArq('/proc/stat');
        const cpu = usoCpu(this._cpuAnt, cpuTxt);
        this._cpuAnt = cpuTxt;
        const temp = this._temp ? numero(lerArq(this._temp)) : null;
        const itens = [
            ['CPU', cpu, '%', 75, 90],
            ['GPU', this._gpu ? numero(lerArq(this._gpu)) : null, '%', 75, 90],
            [PT ? 'MEM' : 'RAM', usoMemoria(lerArq('/proc/meminfo')), '%', 75, 90],
            ['TEMP', temp === null ? null : temp / 1000, '°', 80, 95],
        ];
        const valores = itens.map(i => (i[1] === null ? null : Math.round(i[1])));
        const chave = JSON.stringify(valores);
        if (chave === this._chaveConsumo) return;
        this._chaveConsumo = chave;

        const caixa = new St.BoxLayout();
        itens.forEach(([nome, , unidade, aviso, critico], i) => {
            const v = valores[i];
            const grupo = new St.BoxLayout({x_expand: true, x_align: Clutter.ActorAlign.CENTER});
            const rot = label(nome, 'vm-nome');
            rot.y_align = Clutter.ActorAlign.CENTER;
            grupo.add_child(rot);
            const valor = label(v === null ? '\u2013' : `${v}${unidade}`, 'vm-valor');
            valor.set_style(`color: ${cor(v, aviso, critico)};`);
            grupo.add_child(valor);
            caixa.add_child(grupo);
        });
        this._cCon.trocar(caixa);
        this._posiciona();
    }

    // Padrão: calendário à esquerda; consumo à direita; limites embaixo do consumo.
    // Posição salva vence o padrão; tudo é preso dentro do monitor em que estiver.
    _posiciona() {
        const m = Main.layoutManager.primaryMonitor, s = this._escala(), g = 16 * s;
        const topo = m.y + Main.panel.height + g;
        const direita = c => m.x + m.width - tamanho(c.ator)[0] - g;
        const colocar = (c, x, y) => {
            const [w, h] = tamanho(c.ator);
            if (c.arrastando) return [c.ator.x, c.ator.y, h];
            let [px, py] = this._salvo[c.nome] ?? [x, y];
            const n = Main.layoutManager.monitors.find(q => px >= q.x && px < q.x + q.width && py >= q.y && py < q.y + q.height) ?? m;
            px = Math.min(Math.max(px, n.x), n.x + n.width - w);
            py = Math.min(Math.max(py, n.y), n.y + n.height - h);
            c.ator.set_position(Math.round(px), Math.round(py));
            return [px, py, h];
        };
        colocar(this._cCal, m.x + g, topo);
        const [, yCon, hCon] = colocar(this._cCon, direita(this._cCon), topo);
        if (this._cLim.ator.visible) colocar(this._cLim, direita(this._cLim), yCon + hCon + 22 * s);
    }

    _mudou(c) {
        this._salvo[c.nome] = [c.ator.x, c.ator.y];
        try {
            GLib.mkdir_with_parents(PASTA, 0o755);
            GLib.file_set_contents(POSICOES, JSON.stringify(this._salvo));
        } catch (e) {
            console.error(`Visual Mac: não gravou a posição (${e.message})`);
        }
        this._posiciona();
    }
}
