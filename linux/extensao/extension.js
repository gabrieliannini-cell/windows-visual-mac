// Ponto de entrada: liga widgets e efeito gênio conforme ajustes.txt.
import GLib from 'gi://GLib';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import {lerAjustes} from './logica.js';
import {Genio} from './genio.js';
import {Widgets} from './widgets.js';

function lerAjustesArq() {
    try {
        const [ok, bytes] = GLib.file_get_contents(GLib.build_filenamev([GLib.get_user_data_dir(), 'visual-mac', 'ajustes.txt']));
        return ok ? new TextDecoder().decode(bytes) : null;
    } catch (e) {
        return null; // sem arquivo: padrão, tudo ligado
    }
}

export default class VisualMac extends Extension {
    enable() {
        const ajustes = lerAjustes(lerAjustesArq());
        if (ajustes.widgets) this._widgets = new Widgets();
        if (ajustes.genio) this._genio = new Genio();
    }

    disable() {
        this._genio?.destruir();
        this._widgets?.destruir();
        this._genio = null;
        this._widgets = null;
    }
}
