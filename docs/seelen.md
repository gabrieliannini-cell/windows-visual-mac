# Seelen UI: tema Mac e widgets

Este documento explica o tema e os três widgets deste repositório, para o Seelen UI 2.9.
Tudo vem do código lido. Onde não confirmei algo, eu digo.

## O que é o Seelen UI

Seelen UI é um programa para Windows que desenha uma barra, um dock e pop-ups sobre a área de trabalho.
Projeto: https://github.com/eythaann/Seelen-UI

Aqui ele faz quatro coisas:

- Barra superior transparente (fancy-toolbar), com bateria e um botão de ajustes.
- Dock inferior arredondado (weg), com ícones em placa.
- Pop-ups com visual de macOS, ajustados por CSS.
- Três widgets próprios: Calendário, Central de Controle e Agenda.

## Onde ficam os arquivos

Pasta base: `%APPDATA%\com.seelen.seelen-ui`

- `settings.json`: temas ativos, pacotes de ícones, ajustes por widget e por monitor.
- `data\seelen-weg\state.yml`: itens do dock.
- `data\seelen-fancy-toolbar\state.yml`: itens da barra.
- `themes\`, `widgets\`, `wallpapers\`, `iconpacks\`: temas, widgets, vídeos e ícones.

Feche o Seelen antes de editar. O script usa `taskkill /F /IM seelen-ui.exe`.
O próprio serviço do Seelen reabre o programa depois.

## Ativar tema e widgets à mão

Não testei estes passos. Eles seguem o que o script faz.

1. Copie `seelen\tema` para `themes\mac-gabriel`.
2. Em `settings.json`, defina `"activeThemes": ["@default/theme", "@gabriel/mac"]`.
3. Copie cada pasta `pronto` para `widgets\calendario`, `widgets\central` e `widgets\agenda`.
4. Em `settings.json`, dentro de `byWidget`, adicione `"@gabriel/calendario": {"enabled": true}`.
   Faça o mesmo para `@gabriel/central` e `@gabriel/agenda`.

## Ajustes usados e o motivo

Barra (`@seelen/fancy-toolbar`):

- `hideMode: "On-Overlap"`: pelo nome, a barra some quando uma janela a cobre. Assim a tela cheia fica livre.
- `itemSize` 26, `padding` 4, `delayToShow` 700, `delayToHide` 200.

Vídeo de fundo (`@seelen/wallpaper-manager`):

- `multimonitorBehaviour: "Extend"`: um vídeo só para todos os monitores.
  O comentário do script diz que assim eles ficam no mesmo instante do vídeo.
- O fundo é cadastrado como `type: Layered` (HTML com `<video>`), não como `Video`, para nunca pausar.
  Veja [Fundo para com janela maximizada ou mouse parado](problemas-comuns.md#fundo-para-com-janela-maximizada-ou-mouse-parado).

Dock (`@seelen/weg`):

- `size` 56, `padding` 6, `margin` 8, `spaceBetweenItems` 4, `showInstanceCounter: false`.
- Dois monitores com escala 100%: `size` 70, `padding` 8, `margin` 10, `spaceBetweenItems` 5,
  e sem barra de cima. O comentário diz que o dock fica 25% maior, para igualar ao notebook (escala 125%).

Atalhos: `shortcuts.enabled: false`. O comentário diz que a tecla Windows sozinha fica com outro programa.

Outros: `seasonEvents: false` (sem motivo no script) e `dateFormat: "ddd D MMM  HH:mm"`.

Itens:

- Dock: tira o Media e o "mostrar área de trabalho". Fixa o Claude e adiciona alguns apps.
- Barra: esquerda e centro vazios. A direita tem a bateria (escopo Power) e um botão.
  Clique abre `@gabriel/central`. Botão direito abre a bandeja.

## Widgets

Calendário (`@gabriel/calendario`, preset Desktop):

- Hora, data, grade do mês e os próximos 3 eventos. Dias com evento ficam marcados.
- Clique abre a Agenda. Atualiza a cada minuto.
- Lê `calendario/src/eventos.json`, que vem vazio no repositório.
- Pode ser arrastado com o mouse. A posição fica salva; clique curto abre a agenda.

Central de Controle (`@gabriel/central`, pop-up oculto, abre pelo botão da barra):

- Wi-Fi, Bluetooth e ponto de acesso: liga ou desliga. O texto abre as opções.
- Não perturbe, modo escuro e luz noturna.
- Brilho por monitor, volume, saída de som e mídia em reprodução.
- Bateria com tempo restante. Rodapé com bandeja, captura, bloquear, ajustes e desligar.
- Com aparelho Bluetooth conectado, desligar pede segundo clique em 3 s.

Agenda (`@gabriel/agenda`, pop-up de 860 x 600):

- Visões de dia, semana e mês. Lista de agendas para mostrar ou ocultar.
- Lê `eventos.json` pelo comando `read_data_file`. Sem o arquivo, fica vazio. Esc fecha.
- `agenda/sincronizar.py` existe no repositório. Não o li para este documento.

## CSS do tema

Os arquivos pedem a fonte `Inter Mac`, que não vem no repositório. Sem ela, usam Segoe UI.

- `barra.css`: barra sem fundo nem sombra, texto branco com sombra. Esconde o canto "mostrar área de trabalho".
- `dock.css`: fundo escuro translúcido, cantos de 22 px. Ícone cresce 1,5x sob o mouse, vizinhos 1,22x.
  App que pede atenção quica. Respeita reduced motion.
- `bluetooth-popup.css`, `network-popup.css`: interruptor iOS de 51 x 31, botões em pílula.
- `calendar-popup.css`: hoje em círculo azul. Dia selecionado com fundo suave.
- `context-menu.css`: itens de 36 px. Ação perigosa em vermelho.
- `media-popup.css`: cartão branco. Volume e progresso em trilhos.
- `notifications.css`: largura de 350 px, cartões brancos.
- `quick-settings.css`: tiles brancos. Ícone em círculo azul quando ligado.
- `system-tray.css`: largura de 300 px, linhas de 36 px.
- `user-menu.css`: alvo `.user-popup`. Cabeçalho, listas e separadores.
- `tooltip.css`: balão claro com texto de 17 px.

Todos os pop-ups usam as mesmas variáveis: vidro claro, texto `#1d1d1f`, azul `#007AFF`.

## Ícones

- PNG com fundo em placa. Os PNG não são fornecidos aqui.
- Cada entrada tem `"type": "unique"` e um campo: `path` (caminho do executável) ou `umid` (id de app do Windows).
- O ícone usa `"base": "<nome>.png"` e `"isAproximatelySquare": true`.

## Reconstruir os widgets

- `src\` é o código, que importa `@seelen-ui/lib`. `pronto\` é o resultado empacotado, em IIFE.
- O repositório não tem script de build nem configuração do esbuild. Passos gerais, não testados:
  1. Instale Node e `@seelen-ui/lib` na pasta do widget.
  2. Rode o esbuild sobre `src\index.js`, com saída IIFE para `pronto\index.js`.
  3. Copie `index.html`, `index.css` e `metadata.yml` de `pronto\`.
- No Calendário não há CSS em `src\`. O `pronto\index.css` veio de outra fonte.

## Como desfazer

- `python instalar.py --desfazer` restaura `settings.json` e os dois `state.yml` da pasta `antes`.
  A pasta é criada ao lado do script na primeira execução. Depois reinicia o Seelen.
- Temas, widgets, ícones e vídeos continuam no disco.
  Para tirar o visual à mão, remova `@gabriel/mac` de `activeThemes` e use `enabled: false` nos widgets.
- Reinstalar apaga e recopia as pastas do tema, widgets e ícones. Também remove wallpapers antigos.
