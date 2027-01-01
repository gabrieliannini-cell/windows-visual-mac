# Guia do Visual Mac

`programas/Mac` é um programa só, em C#, que compila com o que já vem no Windows. Ele desenha a barra de cima, o dock, o menu Iniciar, o calendário, os widgets, a central de ajustes, a agenda, a janela de ajustes e o fundo animado.

No computador do autor, com o vídeo de fundo rodando e visível, usou de 7 a 15% de um núcleo e 240 MB de memória com um vídeo de 1920 px de largura (330 MB com um de 5760 px).

## Instalar

1. [Baixe o projeto](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) e extraia.
2. Dê dois cliques em `INSTALAR.cmd`.

O instalador mostra o modelo do computador, pergunta se está certo e oferece só as partes que servem. Nada é instalado sem você responder. Só a ventoinha de ThinkPad pede administrador.

- `INSTALAR.cmd -Simular` só mostra o que ele faria.
- `INSTALAR.cmd -Desfazer` remove o que ele instalou. Seus arquivos de configuração ficam.

O programa fica em `%LOCALAPPDATA%\VisualMac\Mac\Mac.exe` e abre junto com o Windows, por um atalho na pasta Inicializar.

Se você instalou a barra e tem Python 3, o instalador também oferece:

| Widget | Quando é oferecido | Guia |
|---|---|---|
| Consumo | sempre | [consumo.md](consumo.md) |
| Limites do Claude | se existir `~/.claude.json` | [limites-claude.md](limites-claude.md) |
| Google Agenda | se existir `~/Agenda/endereco.txt` | [agenda-google.md](agenda-google.md) |

Use o Python de python.org: o da Microsoft Store não serve para estes widgets.

## Vindo da versão 2.0.0 ou anterior

1. Se você usava o Seelen UI, desfaça antes com a [versão 2.0.0](https://github.com/gabrieliannini-cell/windows-visual-mac/releases/tag/v2.0.0) que você baixou: o desfazer da instalação fácil e, se instalou o vigia de login, a opção `-Remover` dele.
2. Feche o Seelen UI e desligue o início automático dele nas configurações dele. Os dois não rodam juntos: com ele aberto, o instalador pula a barra.
3. Baixe a versão nova e rode `INSTALAR.cmd`.

Quem prefere a opção antiga pode ficar na [versão 2.0.0](https://github.com/gabrieliannini-cell/windows-visual-mac/releases/tag/v2.0.0).

## Dock

- Clique abre o programa, traz para a frente ou minimiza.
- O botão direito num programa mostra as janelas dele, fixa ou remove do dock, abre outra janela ou fecha.
- O botão do meio abre outra janela.
- Arraste um programa fixado para mudar a ordem (não testado).
- O ícone pula quando o programa pede atenção.
- O botão direito numa **faixa vazia do dock** ou no ícone Iniciar abre o menu do Visual Mac: Ajustes do Visual Mac…, Configurações (do Windows), Mostrar bandeja, Fundo animado…, Tirar fundo animado e Sair do Visual Mac.
- Com uma janela cobrindo o dock, ele se esconde. Pare o mouse na borda de baixo para trazê-lo.

## Menu Iniciar

![Menu Iniciar](imagens/iniciar.png)

Abre pelo ícone Iniciar do dock, pela tecla Windows sozinha ou por `Mac.exe --iniciar`. Atalhos como Win+E continuam iguais.

- **Buscar:** comece a digitar. Setas escolhem, `Enter` abre. A última linha procura arquivos no Explorador.
- **Fixados:** na primeira vez, são copiados do menu do Windows. Botão direito fixa ou desafixa. Para mudar a ordem ou o nome, edite `iniciar.txt`.
- **Todos os apps:** a lista completa, em ordem alfabética.
- **Recentes:** os quatro últimos arquivos. A seção some se os itens recentes estiverem desligados nas Configurações do Windows.
- **Energia:** bloquear, suspender, reiniciar e desligar. Os dois últimos pedem um segundo clique.
- `Esc` ou clique fora fecha.

Para a tecla Windows voltar a abrir o menu do Windows, desligue em Ajustes > Menu Iniciar.

## Ajustes do Visual Mac

![Ajustes do Visual Mac](imagens/ajustes.png)

Botão direito no ícone Iniciar ou numa faixa vazia do dock > **Ajustes do Visual Mac…**, ou `Mac.exe --ajustes`. Reúne o que antes só mudava nos arquivos de texto. Quando for preciso reiniciar o programa, aparece um botão para isso.

- **Geral**: abrir com o Windows e esconder a barra de tarefas do Windows.
- **Janelas**: transparência ligada ou não, a força dela e em quais apps.
- **Widgets**: cada um separado, e o botão que devolve todos ao canto de origem.
- **Barra**, **Dock**, **Ícones**, **Fundo** e **Menu Iniciar**.
- **Programas**: liga e desliga as Bolinhas, os Gestos e o Som de teclas, com as opções de cada um. Só aparecem os instalados.

## Barra

Sem configuração, mostra só a bateria e o botão da central de ajustes. Escolha outros itens em `barra.txt` (veja abaixo).

- Volume, rede e bateria abrem as configurações rápidas do Windows.
- A data abre as notificações do Windows.
- O botão da central abre a central de ajustes. Botão direito nele mostra a bandeja. Shift+botão direito abre o menu do Visual Mac.
- Com uma janela maximizada, a barra se esconde. Deixe o mouse no topo por um instante para trazê-la.

## Central de ajustes

![Central de ajustes](imagens/central.png)

- Wi-Fi e Bluetooth ligam e desligam. O Bluetooth pede um segundo clique se houver aparelho conectado ou o Wi-Fi estiver desligado.
- Modo escuro muda o tema do Windows.
- Brilho (tela do notebook e monitores com DDC/CI), volume e saída de som.
- O que está tocando, com anterior, tocar, pausar e próxima.
- Bateria.
- No rodapé: bandeja, captura de tela, bloquear, ajustes e energia (suspender, reiniciar e desligar; os dois últimos pedem dois cliques).
- Cada bloco só aparece se o computador tiver aquele recurso. `Esc` ou clique fora fecha.

Mudar brilho, volume, Wi-Fi e Bluetooth por aqui, e os botões de energia, **não foram testados**.

## Calendário, widgets e agenda

- O calendário mostra hora, data, o mês e os três próximos eventos. Os eventos vêm da [sincronização com o Google Agenda](agenda-google.md).
- Os widgets de consumo e de limites só aparecem depois que os scripts deles gravam dados.
- Arraste qualquer um para onde quiser. A posição fica salva. Eles ficam atrás das janelas.
- Clique no calendário para abrir a agenda.

![Agenda](imagens/agenda.png)

A agenda tem as visões Dia, Semana e Mês. Na lateral, marque ou desmarque cada agenda. Clique num evento para ver horário, local e nome da agenda. Setas andam entre dias, `PageUp` e `PageDown` entre períodos, `Home` volta para hoje e `Esc` fecha.

## Fundo animado

Clique com o botão direito numa faixa vazia do dock, escolha **Fundo animado…** e aponte um vídeo seu. O vídeo não vem com o projeto. **Tirar fundo animado** remove.

- Toca em laço e sem som, atrás dos ícones da área de trabalho.
- É ampliado e cortado para cobrir a tela sem deformar.
- Pausa com a tela coberta por janelas, bloqueada ou suspensa. Depois de 20 segundos assim, sai da memória; ao voltar, continua de onde parou.
- Fora da tomada, para num quadro para poupar a bateria. Para manter tocando, desligue **Pausar na bateria** em Ajustes, **Fundo**.
- Use um vídeo do tamanho da sua tela: um maior só gasta memória. Para cortar o centro de um vídeo largo com o ffmpeg: `ffmpeg -i largo.webm -an -vf crop=1920:1080 -c:v libx264 menor.mp4`.
- A janela de escolha aceita mp4, webm, mov, m4v, wmv e mkv. Abrir ou não depende dos codecs do Windows. Se o vídeo escolhido não tocar, aparece um aviso e ele é descartado; tente um MP4 (H.264).

Para o vídeo do Congresso Nacional usado nas imagens, veja [fundo.md](fundo.md).

## Janelas translúcidas

Explorador de Arquivos, Calculadora, Bloco de Notas, Relógio, Loja e Configurações ficam levemente translúcidos, com o texto junto. Voltam ao normal quando o programa fecha. Em **Ajustes > Janelas** dá para desligar, mudar a força e escolher os apps; vale na hora.

## Arquivos de configuração

Todos ficam em `%LOCALAPPDATA%\VisualMac`. Depois de editar `barra.txt`, `dock.txt` ou os ícones à mão, saia e abra o programa de novo.

| Arquivo | O que é |
|---|---|
| `barra.txt` | Itens da barra, uma palavra por linha |
| `dock.txt` | Programas fixados no dock |
| `iniciar.txt` | Fixados do menu Iniciar (`nome=alvo`); `tecla=nao` desliga a tecla Windows |
| `ajustes.txt` | O que foi mudado em Geral, Janelas, Widgets e Fundo, por exemplo `transparencia=nao`, `transparencia-nivel=40`, `widget-consumo=nao`, `esconder-barra=nao` ou `video-pausa-bateria=nao` |
| `icones\icones.txt` | Ícones trocados |
| `fundo.txt` | Caminho do vídeo de fundo |
| `agenda.txt`, `calendario.txt`, `limites.txt`, `consumo.txt` | Visão da agenda e posição dos widgets (o programa grava sozinho) |
| `dados\` | JSON gravado pelos scripts |
| `mac.log` | Erros |

**`barra.txt`**: as palavras são `nome` (programa em uso, à esquerda), `volume`, `rede`, `bateria`, `central` e `data`. A ordem na tela é fixa. Sem o arquivo, valem `bateria` e `central`. Exemplo:

```
nome
rede
volume
bateria
central
data
```

**`dock.txt`**: um alvo por linha, `.exe`, `.lnk` ou `shell:AppsFolder\AUMID`. Linhas com `#` são comentários. Na primeira vez, o arquivo é criado com o Explorador, os atalhos fixados na barra do Windows e Configurações.

**`icones\icones.txt`**: `chave=arquivo.png`, uma por linha, com o PNG na mesma pasta `icones`. A chave é `iniciar`, `lixeira`, `central` (o botão da barra), o AUMID do aplicativo ou o nome do executável. Exemplo:

```
iniciar=iniciar.png
chrome.exe=chrome.png
```

Dezessete programas do Windows já vêm com ícone próprio, desenhado por `programas/Mac/icones/gerar.py`. Uma linha sua para o mesmo programa vale mais. A linha `embutidos=nao` volta aos ícones do Windows.

## Sair

Use **Sair do Visual Mac** no menu (faixa vazia do dock, ou Shift+botão direito no botão da central). Pelo terminal: `& "$env:LOCALAPPDATA\VisualMac\Mac\Mac.exe" --sair`.

`Mac.exe --com-barra` abre sem esconder a barra de tarefas do Windows.

## A barra de tarefas do Windows

Enquanto o programa está aberto, a barra do Windows fica escondida e em "ocultar automaticamente". Ao sair, ela volta ao modo de antes. Um segundo processo do `Mac.exe` cuida disso se o primeiro travar.

Se ela não voltar, reinicie o "Windows Explorer" no Gerenciador de Tarefas (Ctrl+Shift+Esc).

## O que ele não faz

- A barra e o dock aparecem só no monitor principal.
- O dock não mostra contador de notificações.
- Luz noturna, Não perturbe e Ponto de acesso só abrem as Configurações.
- Não há escolha de modo de energia.

**Não testado:** várias telas, reinício do Windows com a versão nova, e outro computador além do do autor.
