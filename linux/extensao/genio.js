// Efeito gênio ao minimizar e restaurar janelas (420 ms).
// O Shell liga os sinais 'minimize'/'unminimize' no construtor de Main.wm, então eles são bloqueados aqui.
import Clutter from 'gi://Clutter';
import GObject from 'gi://GObject';
import Meta from 'gi://Meta';
import St from 'gi://St';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import {deforma} from './logica.js';

const DURACAO = 420;
const SINAIS = ['minimize', 'unminimize'];
const TIPOS = [Meta.WindowType.NORMAL, Meta.WindowType.DIALOG, Meta.WindowType.MODAL_DIALOG];

const Deformacao = GObject.registerClass(
class Deformacao extends Clutter.DeformEffect {
    _init(alvo) {
        super._init();
        this.alvo = alvo;
        this.p = 0;
        this.set_n_tiles(8, 40);
    }

    vfunc_deform_vertex(largura, altura, vertice) {
        [vertice.x, vertice.y] = deforma(this.p, vertice.x, vertice.y, largura, altura, this.alvo);
    }

    // A janela deformada sai da área original; false = pinta sem recorte (senão corta e deixa rastro).
    vfunc_modify_paint_volume() {
        return false;
    }
});

export class Genio {
    constructor() {
        this._animacoes = new Map(); // ator -> função que conclui a animação
        this._sinais = [];
        const wm = global.window_manager;
        for (const s of SINAIS) GObject.signal_handlers_block_matched(wm, {signalId: s});
        this._sinais.push(wm.connect('minimize', (w, ator) => this._anima(w, ator, true)));
        this._sinais.push(wm.connect('unminimize', (w, ator) => this._anima(w, ator, false)));
        this._sinais.push(wm.connect('kill-window-effects', (w, ator) => this._animacoes.get(ator)?.()));
    }

    // Sinal oposto (ou repetido) conclui a animação em curso antes de começar outra.
    _anima(w, ator, minimizar) {
        this._animacoes.get(ator)?.();
        if (this._tenta(w, ator, minimizar)) return;
        if (minimizar) Main.wm._minimizeWindow(w, ator);
        else Main.wm._unminimizeWindow(w, ator);
    }

    // Devolve false se não puder animar; o chamador usa o caminho padrão do Shell.
    _tenta(w, ator, minimizar) {
        if (Main.overview.visible || !St.Settings.get().enable_animations) return false;
        const janela = ator.meta_window;
        if (!TIPOS.includes(janela.get_window_type())) return false;
        const [largura, altura] = ator.get_size();
        if (!largura || !altura) return false;

        let efeito = null, tl = null, adicionado = false, vivo = true, feito = false;
        let idDestruir = 0;
        const conclui = () => {
            if (feito) return;
            feito = true;
            tl?.stop();
            if (this._animacoes.get(ator) === conclui) this._animacoes.delete(ator);
            if (vivo) {
                ator.disconnect(idDestruir);
                if (adicionado) ator.remove_effect(efeito);
                ator.get_parent()?.queue_redraw();
                if (minimizar) w.completed_minimize(ator);
                else w.completed_unminimize(ator);
            }
        };
        try {
            efeito = new Deformacao(this._alvo(ator, janela));
            efeito.p = minimizar ? 0 : 1;
            tl = new Clutter.Timeline({actor: ator, duration: DURACAO});
            tl.connect('new-frame', () => {
                const t = tl.get_progress();
                const s = t * t * (3 - 2 * t);
                efeito.p = minimizar ? s : 1 - s;
                efeito.invalidate();
                ator.get_parent()?.queue_redraw(); // só a janela redesenharia apenas a área original
            });
            tl.connect('completed', conclui);
            idDestruir = ator.connect('destroy', () => {
                vivo = false;
                conclui();
            });
            this._animacoes.set(ator, conclui);
            ator.add_effect(efeito);
            adicionado = true;
            tl.start();
            return true;
        } catch (e) {
            console.error(`Visual Mac: efeito gênio falhou, usando o padrão (${e.message})`);
            feito = true;
            tl?.stop();
            if (idDestruir && vivo) ator.disconnect(idDestruir);
            if (adicionado && vivo) ator.remove_effect(efeito);
            this._animacoes.delete(ator);
            return false;
        }
    }

    // Alvo: ícone da janela (coordenadas globais), ou centro inferior do monitor. Converte para o ator.
    _alvo(ator, janela) {
        const [ax, ay] = ator.get_transformed_position();
        let [ok, r] = janela.get_icon_geometry();
        if (!ok) {
            const m = Main.layoutManager.monitors[janela.get_monitor()] ?? Main.layoutManager.primaryMonitor;
            r = {x: m.x + m.width / 2 - 20, y: m.y + m.height - 40, width: 40, height: 40};
        }
        return {x: r.x - ax, y: r.y - ay, w: r.width, h: r.height};
    }

    destruir() {
        for (const conclui of [...this._animacoes.values()]) conclui();
        const wm = global.window_manager;
        for (const id of this._sinais) wm.disconnect(id);
        this._sinais = [];
        for (const s of SINAIS) GObject.signal_handlers_unblock_matched(wm, {signalId: s});
    }
}
