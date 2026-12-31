#!/usr/bin/env bash
# Instalador Linux: deixa o GNOME (Ubuntu 24.04+, GNOME 46 a 50) com cara de macOS. Sem sudo.
#   ./instalar.sh [--simular] [--sim] [--desfazer] [--ajuda]
set -euo pipefail

LINUX=$(cd "$(dirname "$0")" && pwd)
RAIZ=$(dirname "$LINUX")
DADOS=${XDG_DATA_HOME:-$HOME/.local/share}
BASE=$DADOS/visual-mac
CFG=${XDG_CONFIG_HOME:-$HOME/.config}
UUID=visual-mac@gabrieliannini-cell.github.io
DING=ding@rastersoft.com
INI='/* visual-mac início */'
FIM='/* visual-mac fim */'
AWK_TIRA='$0==a{s=1} !s{print} $0==b{s=0}'
OS_RELEASE=${VISUAL_MAC_OS_RELEASE:-/etc/os-release}
SIMULAR=0 SIM=0 DESFAZER=0 FALHOU=0
FEITOS=()
AJUSTES=(
  "org.gnome.desktop.wm.preferences|button-layout|'close,minimize,maximize:'"
  "org.gnome.shell.extensions.dash-to-dock|dock-position|'BOTTOM'"
  "org.gnome.shell.extensions.dash-to-dock|extend-height|false"
  "org.gnome.shell.extensions.dash-to-dock|dash-max-icon-size|48"
  "org.gnome.shell.extensions.dash-to-dock|click-action|'minimize-or-previews'"
  "org.gnome.shell.extensions.dash-to-dock|show-trash|true"
  "org.gnome.shell.extensions.dash-to-dock|show-mounts|false"
  "org.gnome.shell.extensions.dash-to-dock|custom-theme-shrink|true"
  "org.gnome.shell.extensions.dash-to-dock|transparency-mode|'FIXED'"
  "org.gnome.shell.extensions.dash-to-dock|background-opacity|0.45"
)

msg() { echo "$*"; }
aviso() { echo "aviso: $*"; }
recusa() { echo "erro: $*" >&2; exit 1; }
ajuda() {
  cat <<'EOF'
Uso: ./instalar.sh [--simular] [--sim] [--desfazer] [--ajuda]
  --simular   mostra cada ação e não altera nada
  --sim       aceita tudo sem perguntar
  --desfazer  volta ao que estava antes
  --ajuda     mostra esta ajuda
EOF
}
esc() { printf '%s' "${1//%/%%}"; }  # systemd: % é especial

# Roda o comando, ou só mostra se for --simular. Falha avisa e segue.
faz() {
  if ((SIMULAR)); then msg "  faria: $*"; return 0; fi
  if "$@" </dev/null; then return 0; fi
  aviso "falhou: $*"; FALHOU=1
}

# Pergunta sim/não (padrão sim). Com --sim ou --simular, responde sim sem perguntar.
pergunta() {
  if ((SIM || SIMULAR)); then return 0; fi
  local r=
  read -r -p "$1 [S/n] " r || true
  case $r in ''|[sSyY]*) return 0 ;; *) return 1 ;; esac
}

verifica() {
  if [ "$(id -u)" -eq 0 ]; then recusa "não rode como root. O instalador não precisa de sudo."; fi
  [ -r "$OS_RELEASE" ] || recusa "não achei $OS_RELEASE"
  local ids
  ids=$(. "$OS_RELEASE"; echo "${ID:-} ${ID_LIKE:-}")
  case " $ids " in *ubuntu*) ;; *) recusa "só serve para base Ubuntu (ID ou ID_LIKE em $OS_RELEASE)." ;; esac
  local v=
  if command -v gnome-shell >/dev/null 2>&1; then
    v=$(gnome-shell --version 2>/dev/null | grep -oE '[0-9]+' | head -n1 || true)
  fi
  if [ -z "$v" ] || [ "$v" -lt 46 ]; then
    recusa "precisa de GNOME Shell 46 a 50 (encontrado: ${v:-nenhum}). Mint, Kubuntu etc. usam outro ambiente de área de trabalho; este instalador é só para GNOME."
  fi
  if [ "$v" -gt 50 ]; then aviso "GNOME Shell $v é mais novo que o testado (46 a 50)."; fi
  msg "Este computador: Ubuntu, GNOME Shell $v."
}

# Lista GVariant de uuids (enabled/disabled-extensions): add (sem duplicar) ou del.
lista_editar() {
  python3 -c "import ast,sys; l=ast.literal_eval(sys.argv[1].replace('@as ','')); u=sys.argv[2]; l=[x for x in l if x!=u]+([u] if sys.argv[3]=='add' else []); print('['+', '.join(repr(x) for x in l)+']')" "$1" "$2" "$3"
}
lista_mexe() { # chave uuid add|del
  local atual nova
  if ! atual=$(gsettings get org.gnome.shell "$1") || ! nova=$(lista_editar "$atual" "$2" "$3"); then
    aviso "não consegui ler $1"; FALHOU=1; return 0
  fi
  faz gsettings set org.gnome.shell "$1" "$nova"
}

# Muda uma chave guardando o valor original em antes.tsv (só na primeira vez).
ajusta() { # esquema chave valor
  local atual
  if ! gsettings writable "$1" "$2" >/dev/null 2>&1; then aviso "pulado: $1 $2 não existe"; return 0; fi
  if ((SIMULAR)); then msg "  faria: gsettings set $1 $2 $3"; return 0; fi
  atual=$(gsettings get "$1" "$2")
  # Chave no padrão volta com reset, para não ficar fixada como escolha do usuário.
  if command -v dconf >/dev/null 2>&1 && [ -z "$(dconf read "/${1//.//}/$2")" ]; then atual=@padrao; fi
  grep -qF "$1"$'\t'"$2"$'\t' "$BASE/antes.tsv" 2>/dev/null || printf '%s\t%s\t%s\n' "$1" "$2" "$atual" >> "$BASE/antes.tsv"
  faz gsettings set "$1" "$2" "$3"
}

# Sem os dois marcadores, em ordem, o awk apagaria o CSS do usuário que vem depois.
css_quebrado() {
  local n
  [ -f "$1" ] || return 1
  n=$(grep -xF -e "$INI" -e "$FIM" "$1" || true)
  if [ -z "$n" ] || [ "$n" = "$INI"$'\n'"$FIM" ]; then return 1; fi
  aviso "$1: marcadores do visual-mac incompletos. Apague o bloco à mão."; FALHOU=1
}
# Bloco CSS no FIM do arquivo (o @import do usuário precisa ficar no topo), trocando um bloco antigo.
css_poe() {
  local arq=$1
  if [ -L "$arq" ]; then aviso "$arq é link simbólico: pulado"; return 0; fi
  if css_quebrado "$arq"; then return 0; fi
  if ((SIMULAR)); then msg "  faria: bloco CSS em $arq"; return 0; fi
  mkdir -p "$(dirname "$arq")"
  touch "$arq"
  awk -v a="$INI" -v b="$FIM" "$AWK_TIRA" "$arq" > "$arq.vm-tmp"
  { echo "$INI"; case $arq in *gtk-3.0*) grep -v -e '-gtk-icon-size' "$LINUX/gtk.css" ;; *) cat "$LINUX/gtk.css" ;; esac; printf '\n%s\n' "$FIM"; } >> "$arq.vm-tmp"
  mv "$arq.vm-tmp" "$arq"
}
# Tira só o bloco; apaga o arquivo se ficar vazio.
css_tira() {
  local arq=$1
  if [ -L "$arq" ] || [ ! -f "$arq" ] || ! grep -qxF "$INI" "$arq"; then return 0; fi
  if css_quebrado "$arq"; then return 0; fi
  if ((SIMULAR)); then msg "  faria: tirar bloco CSS de $arq"; return 0; fi
  if ! awk -v a="$INI" -v b="$FIM" "$AWK_TIRA" "$arq" > "$arq.vm-tmp"; then aviso "falhou: $arq"; FALHOU=1; return 0; fi
  if grep -q '[^[:space:]]' "$arq.vm-tmp"; then mv "$arq.vm-tmp" "$arq"; else rm -f "$arq.vm-tmp" "$arq"; fi
}

ding_desliga() {
  local marca=$BASE/ding-desligado da
  if ((SIMULAR)); then msg "  faria: desligar $DING"; return 0; fi
  da=$(gsettings get org.gnome.shell disabled-extensions)
  if [[ $da == *"$DING"* ]]; then return 0; fi  # já estava desligado: não é nosso para religar
  lista_mexe disabled-extensions "$DING" add
  touch "$marca"
}

parte_aparencia() {
  pergunta "Aparência do GNOME (botões à esquerda, dock embaixo, transparência)?" || return 0
  local linha sc k v
  for linha in "${AJUSTES[@]}"; do
    IFS='|' read -r sc k v <<<"$linha"
    ajusta "$sc" "$k" "$v"
  done
  FEITOS+=(aparência)
}

parte_bolinhas() {
  pergunta "Bolinhas (botões de janela redondos estilo macOS) em GTK 3 e 4?" || return 0
  css_poe "$CFG/gtk-3.0/gtk.css"
  css_poe "$CFG/gtk-4.0/gtk.css"
  FEITOS+=(bolinhas)
}

parte_extensao() {
  if [ ! -d "$LINUX/extensao" ]; then aviso "linux/extensao não existe: parte pulada"; return 0; fi
  pergunta "Fonte e extensão (widgets e efeito gênio)?" || return 0
  local fontes=$DADOS/fonts/visual-mac ext=$DADOS/gnome-shell/extensions/$UUID
  faz mkdir -p "$fontes"
  faz cp "$RAIZ"/programas/Mac/fontes/InterMac-*.ttf "$RAIZ/programas/Mac/fontes/OFL.txt" "$fontes/"
  if command -v fc-cache >/dev/null; then faz fc-cache -f "$fontes"; fi
  faz rm -rf "$ext"
  faz mkdir -p "$ext"
  faz cp -r "$LINUX/extensao/." "$ext/"
  ajusta org.gnome.shell disable-user-extensions false
  lista_mexe enabled-extensions "$UUID" add
  lista_mexe disabled-extensions "$UUID" del
  FEITOS+=("fonte e extensão")
}

parte_ding() {
  pergunta "Desligar os ícones da área de trabalho? A janela deles cobre os widgets e impede clicar e arrastar." || return 0
  ding_desliga
}

parte_limites() {
  [ -f "$HOME/.claude.json" ] || return 0
  pergunta "Widget de limites do Claude?" || return 0
  local dst=$BASE/limites unidade=$CFG/systemd/user/visual-mac-limites.service
  faz mkdir -p "$dst" "$(dirname "$unidade")"
  faz cp "$RAIZ/programas/Dados/limites.py" "$dst/"
  if ((SIMULAR)); then msg "  faria: escrever $unidade"; else
    cat > "$unidade" <<EOF
[Unit]
Description=Visual Mac - limites do Claude

[Service]
Type=simple
ExecStart=/usr/bin/python3 "$(esc "$dst/limites.py")"
Restart=no
Environment="PATH=$(esc "$PATH")"

[Install]
WantedBy=default.target
EOF
  fi
  faz systemctl --user daemon-reload
  faz systemctl --user enable visual-mac-limites.service
  faz systemctl --user restart visual-mac-limites.service
  FEITOS+=(limites)
}

parte_agenda() {
  [ -f "$HOME/Agenda/endereco.txt" ] || return 0
  pergunta "Widget da Agenda do Google?" || return 0
  local dst=$BASE/agenda dir=$CFG/systemd/user
  faz mkdir -p "$dst" "$dir"
  faz cp "$RAIZ/programas/Dados/sincronizar.py" "$dst/"
  if ((SIMULAR)); then msg "  faria: escrever units da agenda em $dir"; else
    cat > "$dir/visual-mac-agenda.service" <<EOF
[Unit]
Description=Visual Mac - sincroniza a Agenda do Google

[Service]
Type=oneshot
ExecStart=/usr/bin/python3 "$(esc "$dst/sincronizar.py")"
EOF
    cat > "$dir/visual-mac-agenda.timer" <<EOF
[Unit]
Description=Visual Mac - timer da Agenda

[Timer]
OnStartupSec=1min
OnUnitActiveSec=1h

[Install]
WantedBy=timers.target
EOF
  fi
  faz systemctl --user daemon-reload
  faz systemctl --user enable --now visual-mac-agenda.timer
  FEITOS+=(agenda)
}

parte_cursor() {
  if [ ! -d "$DADOS/icons/macOS" ] && [ ! -d "$HOME/.icons/macOS" ]; then return 0; fi
  pergunta "Cursor macOS (pasta macOS de ícones encontrada)?" || return 0
  ajusta org.gnome.desktop.interface cursor-theme "'macOS'"
  FEITOS+=(cursor)
}

parte_sons() {
  if ! python3 -c 'import numpy' >/dev/null 2>&1; then
    aviso "sons: falta numpy. Instale com: sudo apt install python3-numpy"; return 0
  fi
  pergunta "Sons estilo Mac (sintetizados, sem nada da Apple)?" || return 0
  faz python3 "$RAIZ/sons/sons_mac.py"
  FEITOS+=(sons)
}

desfazer() {
  if [ ! -d "$BASE" ]; then msg "Nada instalado por este instalador."; return 0; fi
  local sc k v u unidades=0
  if [ -f "$BASE/antes.tsv" ]; then
    while IFS=$'\t' read -r sc k v; do
      if [ "$v" = @padrao ]; then faz gsettings reset "$sc" "$k"; else faz gsettings set "$sc" "$k" "$v"; fi
    done < "$BASE/antes.tsv"
  fi
  for u in visual-mac-agenda.timer visual-mac-agenda.service visual-mac-limites.service; do
    if [ -f "$CFG/systemd/user/$u" ]; then
      # a unidade da agenda não tem [Install]: só o timer é desligado
      if [ "$u" = visual-mac-agenda.service ]; then faz systemctl --user stop "$u"; else faz systemctl --user disable --now "$u"; fi
      faz rm -f "$CFG/systemd/user/$u"
      unidades=1
    fi
  done
  if ((unidades)); then faz systemctl --user daemon-reload; fi
  css_tira "$CFG/gtk-3.0/gtk.css"
  css_tira "$CFG/gtk-4.0/gtk.css"
  faz rm -rf "$DADOS/gnome-shell/extensions/$UUID"
  lista_mexe enabled-extensions "$UUID" del
  faz rm -rf "$DADOS/fonts/visual-mac"
  if command -v fc-cache >/dev/null; then faz fc-cache -f; fi
  if [ -f "$BASE/ding-desligado" ]; then
    lista_mexe disabled-extensions "$DING" del
    faz rm -f "$BASE/ding-desligado"
  fi
  if [ -f "$BASE/sons-antes.json" ]; then faz python3 "$RAIZ/sons/sons_mac.py" --desfazer; fi
  if ((FALHOU)); then
    aviso "algo falhou: $BASE foi mantido, com os valores originais. Rode --desfazer de novo."
  else
    faz rm -rf "$BASE"
    msg "Desfeito."
  fi
}

instalar() {
  faz mkdir -p "$BASE"
  parte_aparencia
  parte_bolinhas
  parte_extensao
  parte_ding
  parte_limites
  parte_agenda
  parte_cursor
  parte_sons
  if ((SIMULAR)); then
    msg "Simulação: nada foi alterado."
  else
    msg "Pronto. Instalado: ${FEITOS[*]:-nada}. Para desfazer: ./instalar.sh --desfazer"
    msg "Saia da sessão e entre de novo para a extensão e as bolinhas aparecerem."
  fi
  if ((FALHOU)); then aviso "houve falhas (veja acima)"; exit 1; fi
}

for a in "$@"; do
  case $a in
    --simular) SIMULAR=1 ;;
    --sim) SIM=1 ;;
    --desfazer) DESFAZER=1 ;;
    --ajuda) ajuda; exit 0 ;;
    *) echo "opção desconhecida: $a" >&2; ajuda >&2; exit 2 ;;
  esac
done

verifica
if ((DESFAZER)); then
  desfazer
  if ((FALHOU)); then exit 1; fi
  exit 0
fi
if [ "$SIM" -eq 0 ] && [ "$SIMULAR" -eq 0 ] && [ ! -t 0 ]; then
  recusa "sem terminal para perguntar. Rode no terminal ou use --sim."
fi
instalar
