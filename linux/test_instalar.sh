#!/usr/bin/env bash
# Testa instalar.sh com HOME temporário e comandos falsos. Não toca no sistema.
set -euo pipefail

LINUX=$(cd "$(dirname "$0")" && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
falha() { echo "test_instalar: FALHOU: $*" >&2; exit 1; }

# Cópia do repositório com arquivos de mentira (nunca roda sons_mac.py de verdade)
R=$TMP/repo
mkdir -p "$R/linux/extensao" "$R/programas/Dados" "$R/programas/Mac/fontes" "$R/sons"
cp "$LINUX/instalar.sh" "$LINUX/gtk.css" "$R/linux/"
echo '//' > "$R/linux/extensao/extension.js"
echo '{}' > "$R/linux/extensao/metadata.json"
echo mock > "$R/programas/Dados/limites.py"
echo mock > "$R/programas/Dados/sincronizar.py"
echo mock > "$R/programas/Mac/fontes/InterMac-Regular.ttf"
echo mock > "$R/programas/Mac/fontes/OFL.txt"
echo mock > "$R/sons/sons_mac.py"
INST=$R/linux/instalar.sh

# Comandos falsos
BIN=$TMP/bin; mkdir -p "$BIN"
cat > "$BIN/gsettings" <<'EOF'
#!/usr/bin/env bash
# falso: cada chave vira o arquivo $GS/<esquema>.<chave>
f="$GS/$2.$3"
case $1 in
  get) [ -f "$f" ] || exit 1; cat "$f"; echo ;;
  set) [ -f "$f" ] || exit 1; [ "${FAKE_FALHA:-}" != "$3" ] || exit 1; printf '%s' "$4" > "$f" ;;
  writable) [ -f "$f" ] || exit 1; echo true ;;
esac
EOF
cat > "$BIN/gnome-shell" <<'EOF'
#!/usr/bin/env bash
echo "GNOME Shell 46.0"
EOF
cat > "$BIN/systemctl" <<'EOF'
#!/usr/bin/env bash
echo "systemctl $*" >> "$LOG"
EOF
cat > "$BIN/fc-cache" <<'EOF'
#!/usr/bin/env bash
echo "fc-cache $*" >> "$LOG"
EOF
cat > "$BIN/id" <<'EOF'
#!/usr/bin/env bash
echo 1000
EOF
cat > "$BIN/python3" <<'EOF'
#!/usr/bin/env bash
# falso: sons_mac.py é interceptado (nunca roda); numpy segue FAKE_NUMPY; o resto vai ao python real
set -o pipefail
case "$*" in *sons_mac.py*) echo "sons_mac.py $*" >> "$LOG"; exit 0 ;; esac
if [ "${1:-}" = -c ] && [[ "${2:-}" == *numpy* ]]; then exit "${FAKE_NUMPY:-1}"; fi
python "$@" | tr -d '\r'
EOF
chmod +x "$BIN"/*

export GS=$TMP/gs LOG=$TMP/log FAKE_NUMPY=0
export VISUAL_MAC_OS_RELEASE=$TMP/os-release
export HOME=$TMP/home PATH=$BIN:$PATH
unset XDG_DATA_HOME XDG_CONFIG_HOME
mkdir -p "$HOME" "$GS" "$HOME/Agenda" "$HOME/.config/gtk-3.0"
printf 'NAME="Ubuntu"\nID=ubuntu\nVERSION_ID="24.04"\n' > "$TMP/os-release"
touch "$HOME/.claude.json"
echo x > "$HOME/Agenda/endereco.txt"

# Valores iniciais (chave|valor GVariant). background-opacity de propósito fica de fora: deve ser pulada.
SEEDS=(
  "org.gnome.desktop.wm.preferences.button-layout|'appmenu:minimize,maximize,close'"
  "org.gnome.shell.extensions.dash-to-dock.dock-position|'LEFT'"
  "org.gnome.shell.extensions.dash-to-dock.extend-height|true"
  "org.gnome.shell.extensions.dash-to-dock.dash-max-icon-size|64"
  "org.gnome.shell.extensions.dash-to-dock.click-action|'focus'"
  "org.gnome.shell.extensions.dash-to-dock.show-trash|false"
  "org.gnome.shell.extensions.dash-to-dock.show-mounts|true"
  "org.gnome.shell.extensions.dash-to-dock.custom-theme-shrink|false"
  "org.gnome.shell.extensions.dash-to-dock.transparency-mode|'DYNAMIC'"
  "org.gnome.shell.extensions.dash-to-dock.custom-background-color|'#123456'"
  "org.gnome.shell.enabled-extensions|['outra@x.y']"
  "org.gnome.shell.disabled-extensions|['zz@x.y']"
  "org.gnome.shell.disable-user-extensions|true"
  "org.gnome.desktop.interface.cursor-theme|'Adwaita'"
)
for s in "${SEEDS[@]}"; do printf '%s' "${s#*|}" > "$GS/${s%%|*}"; done
CSS3=$HOME/.config/gtk-3.0/gtk.css
printf '@import url("tema.css");\n.usuario { color: red; }\n' > "$CSS3"
cp "$CSS3" "$TMP/css-original"

estado() { { find "$HOME" "$GS" | sort; find "$HOME" "$GS" -type f -exec cksum {} + | sort; }; }
DATA=$HOME/.local/share
UNIT=$HOME/.config/systemd/user

# 1. --simular, recusas e opções: nada muda
antes=$(estado)
bash "$INST" --simular > "$TMP/simular.txt" || falha "--simular saiu com erro"
[ "$(estado)" = "$antes" ] || falha "--simular mudou algo"
grep -q 'faria' "$TMP/simular.txt" || falha "--simular não mostrou ações"
rc=0; bash "$INST" < /dev/null > "$TMP/semtty.txt" 2>&1 || rc=$?
[ "$rc" = 1 ] || falha "sem terminal e sem --sim deveria sair com 1 (saiu $rc)"
[ "$(estado)" = "$antes" ] || falha "sem terminal mudou algo"
rc=0; bash "$INST" --xyz > /dev/null 2>&1 || rc=$?
[ "$rc" = 2 ] || falha "opção desconhecida deveria sair com 2 (saiu $rc)"

# 2. instalar --sim duas vezes: nada duplica, nada é regravado
bash "$INST" --sim > "$TMP/inst1.txt" || falha "instalar --sim (1) falhou"
depois1=$(estado)
bash "$INST" --sim > "$TMP/inst2.txt" || falha "instalar --sim (2) falhou"
[ "$(estado)" = "$depois1" ] || falha "segunda instalação mudou algo (bloco, uuid ou antes.tsv)"
[ "$(grep -c 'visual-mac início' "$CSS3")" -eq 1 ] || falha "bloco CSS duplicado"
[ "$(head -n1 "$CSS3")" = '@import url("tema.css");' ] || falha "@import saiu do topo"
grep -qxF '.usuario { color: red; }' "$CSS3" || falha "CSS do usuário perdido"
[ "$(grep -o 'visual-mac@gabrieliannini-cell' "$GS/org.gnome.shell.enabled-extensions" | wc -l)" -eq 1 ] || falha "uuid duplicado"
[ "$(cat "$GS/org.gnome.shell.extensions.dash-to-dock.dock-position")" = "'BOTTOM'" ] || falha "dock não mudou"
[ "$(cat "$GS/org.gnome.shell.extensions.dash-to-dock.custom-background-color")" = "'#123456'" ] || falha "custom-background-color foi mexida"
[ ! -e "$GS/org.gnome.shell.extensions.dash-to-dock.background-opacity" ] || falha "chave inexistente foi criada"
[ -f "$HOME/.config/gtk-4.0/gtk.css" ] || falha "gtk-4.0 não criado"
[ -f "$DATA/gnome-shell/extensions/visual-mac@gabrieliannini-cell.github.io/metadata.json" ] || falha "extensão não copiada"
[ -f "$UNIT/visual-mac-limites.service" ] && [ -f "$UNIT/visual-mac-agenda.timer" ] || falha "units não criadas"
grep -q 'sons_mac.py' "$LOG" || falha "sons_mac.py não foi interceptado"

# 3. --desfazer devolve os valores e arquivos originais
bash "$INST" --desfazer > "$TMP/desfazer.txt" || falha "--desfazer saiu com erro"
for s in "${SEEDS[@]}"; do
  [ "$(cat "$GS/${s%%|*}")" = "${s#*|}" ] || falha "${s%%|*} ficou '$(cat "$GS/${s%%|*}")'"
done
cmp -s "$CSS3" "$TMP/css-original" || falha "CSS não voltou ao original"
[ ! -e "$HOME/.config/gtk-4.0/gtk.css" ] || falha "gtk-4.0 ficou"
[ ! -e "$DATA/visual-mac" ] || falha "pasta visual-mac ficou"
[ ! -e "$DATA/gnome-shell/extensions/visual-mac@gabrieliannini-cell.github.io" ] || falha "extensão ficou"
[ ! -e "$UNIT/visual-mac-limites.service" ] || falha "unit ficou"
grep -q 'disable --now visual-mac-agenda.timer' "$LOG" || falha "timer não foi desligado"

# 4. item que falha no desfazer: avisa, segue, mantém antes.tsv e sai com 1
bash "$INST" --sim > /dev/null || falha "reinstalação falhou"
rc=0; FAKE_FALHA=dash-max-icon-size bash "$INST" --desfazer > "$TMP/falha.txt" || rc=$?
[ "$rc" = 1 ] || falha "undo com falha deveria sair com 1 (saiu $rc)"
[ -f "$DATA/visual-mac/antes.tsv" ] || falha "antes.tsv não foi mantido"
[ "$(cat "$GS/org.gnome.shell.extensions.dash-to-dock.dock-position")" = "'LEFT'" ] || falha "item bom não voltou após falha"

echo "test_instalar: OK"
