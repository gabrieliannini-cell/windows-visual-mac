// Gera pronto/index.js sem npm: reaproveita a @seelen-ui/lib ja empacotada no widget de limites.
// ponytail: depende dos nomes minificados T, g e c daquele pacote; se ele for refeito, use o esbuild.
import { readFileSync, writeFileSync } from "node:fs";
const ler = (p) => readFileSync(new URL(p, import.meta.url), "utf8");
const pacote = ler("../limites/pronto/index.js"), corte = pacote.indexOf("var Gt=new Intl.DateTimeFormat");
if (corte < 0) throw new Error("pacote de limites mudou");
const logica = ler("src/logica.js").replaceAll("export ", "");
const app = ler("src/index.js").replace(/^import .*\r?\n/gm, "");
writeFileSync(new URL("pronto/index.js", import.meta.url),
  `${pacote.slice(0, corte)}(()=>{const Widget=T,invoke=g,SeelenCommand=c;\n${logica}\n${app}})();})();\n`);
