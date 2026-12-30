# windows-visual-mac

Deixa o Windows 11 com cara de macOS: barra e dock próprios (ou no Seelen UI), widgets, tema, fundo animado do Congresso Nacional, cursor, sons e alguns programas auxiliares.

![Área de trabalho](docs/imagens/area-de-trabalho.png)
![Dock](docs/imagens/dock.png)
![Bolinhas](docs/imagens/bolinhas.png)

[English](README.md)

![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
![Seelen UI 2.9](https://img.shields.io/badge/Seelen%20UI-2.9-blue)
![Python](https://img.shields.io/badge/Python-3.12-3776AB)
![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.0-512BD4)

## Recursos

- 🍎 Barra superior, dock e calendário no estilo macOS, em um programa próprio, sem Seelen UI ([guia](docs/mac.md)).
- 🎨 Opção com o Seelen UI 2.9: tema CSS próprio e mais widgets.
- 🗓️ Widgets de calendário, central de ajustes e agenda.
- 📈 Widget com os limites de uso do Claude ([guia](docs/limites-claude.md)).
- 🌡️ Widget pequeno com uso de CPU, GPU e memória, e a temperatura ([guia](docs/consumo.md)).
- 🏛️ Fundo animado do Congresso Nacional, em loop.
- 🔴 Bolinhas: botões verde, amarelo e vermelho nas janelas, com efeito gênio ao minimizar.
- ⌨️ SomTeclas: som de digitação.
- 🖱️ Cursor e sons no estilo macOS.
- 📊 Monitor de CPU e GPU em Python.
- 🌐 Tema do Chrome com cores inspiradas no Safari ([guia](docs/chrome.md)).
- 🧹 Limpeza opcional do Windows: Xbox, Epic, telemetria e Windows Update ([guia](docs/limpeza.md)).
- 🌀 Controle da ventoinha para alguns notebooks Lenovo, com suporte experimental a ThinkPads de 2008 a 2014, e dicas para baixar o calor ([guia](docs/calor.md)).
- 💤 Fechar a tampa hiberna o notebook ([guia](docs/calor.md#fechar-a-tampa-e-hibernar)).
- 👆 Gestos de quatro dedos para touchpads ELAN antigos, que não são "de precisão" ([guia](docs/gestos.md)).

Este projeto não tem vínculo com a Apple nem com a Microsoft.

## Materiais de terceiros

Este repositório não distribui vídeos, ícones de marcas, cursores nem fontes de terceiros. Baixe cada um na fonte indicada.

| Material | Autor | Licença | Link | Onde colocar |
|---|---|---|---|---|
| Seelen UI 2.9 | eythaann | conferir no repositório | https://github.com/eythaann/Seelen-UI | instalar o programa (pacote `Seelen.SeelenUI`) |
| Vídeo do Congresso (original.mp4) | João Pavese (Pexels 30179035) | Licença Pexels: não permite redistribuir em plataformas de vídeo ou papel de parede | https://www.pexels.com/video/brasilia-s-iconic-congress-building-reflecting-pool-30179035/ | `fundo/congresso/original.mp4` |
| apple_cursor v2.0.1 | ful1e5 | GPL-3.0 | https://github.com/ful1e5/apple_cursor/releases | extrair em `cursor/cursor_baixado/x/` |
| Fonte Inter (opcional) | Rasmus Andersson (rsms) | SIL OFL 1.1 | https://github.com/rsms/inter | instalar no Windows e trocar `Inter Mac` por `Inter` nos CSS; sem isso, o tema usa Segoe UI |
| Som de teclado | C40115 (Wikimedia Commons) | CC BY 4.0 | link em `programas/SomTeclas/sons/CREDITOS.txt` | já incluído em `programas/SomTeclas/sons/` |
| PawnIO e módulo LpcACPIEC (só ThinkPad) | namazso | conferir no repositório | https://pawnio.eu | o `INSTALAR.cmd` baixa e confere |
| ffmpeg | projeto ffmpeg | conferir na distribuição usada | https://ffmpeg.org | instalar e deixar no PATH |

## Aviso importante

- Mexe no registro do usuário (cursor, sons, animações, atalhos) e no Seelen UI.
- Alguns passos exigem administrador: `ajustes/unificar.ps1`, `ajustes/limpeza.ps1`, `ajustes/tampa.ps1` e `instalacao/ativar.ps1`.
- O atalho Win+D fecha a janela da frente quando ela tem bolinhas, em vez de mostrar a área de trabalho.
- A tecla Windows sozinha fica desativada: apertá-la não abre o menu Iniciar.
- Teste em um backup ou em uma conta de teste antes de usar no seu dia a dia.

## Requisitos

- Windows 11 (testado em Windows 11 Home).
- Para o `INSTALAR.cmd`, mais nada, exceto Python na ventoinha de Lenovo que não é ThinkPad. O resto da lista vale para a instalação a partir do zero.
- Seelen UI 2.9.
- Python (testado com 3.12) e `pip install numpy pillow pyyaml`. `numpy` é usado por `sons_mac.py` e `congresso_natural.py`; `pillow` por `congresso_natural.py`; `pyyaml` por `instalar.py` e `montar.py`. Os demais scripts usam só a biblioteca padrão.
- ffmpeg com os filtros `vidstab` e o codificador `vp9_qsv` (usado pelos scripts de fundo). `vp9_qsv` depende de GPU Intel com Quick Sync; em outras máquinas o script de fundo precisa de outro codificador.
- Os programas em C# compilam com o `csc.exe` do .NET Framework 4.0, que já vem no Windows.

## Instalação fácil

Sem Seelen UI e sem Python. Só a ventoinha de ThinkPad pede administrador.

1. [Baixe este projeto](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) e extraia.
2. Dê dois cliques em `INSTALAR.cmd`.

Ele detecta o computador, pergunta se está certo e oferece só o que serve: barra, dock e calendário; Bolinhas; gestos para touchpad ELAN antigo; ventoinha para alguns Lenovo. Nada é instalado sem você responder. `INSTALAR.cmd -Simular` só mostra o que faria, e `INSTALAR.cmd -Desfazer` remove. Veja o [guia](docs/mac.md).

## Com o Seelen UI: tema e calendário

Sem administrador e sem Python. Só mexe no Seelen UI e dá para desfazer.

1. Instale o [Seelen UI](https://github.com/eythaann/Seelen-UI) 2.9 e abra uma vez.
2. [Baixe este projeto](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) e extraia.
3. Abra o PowerShell na pasta extraída e rode `powershell -ExecutionPolicy Bypass -File .\instalar-facil.ps1`.

Para desfazer, rode o mesmo comando com `-Desfazer` no fim. Ele restaura o `settings.json` salvo antes da primeira instalação; o que você mudou no Seelen depois disso se perde.

## Instalação a partir do zero

1. Instale o Seelen UI 2.9.
2. Instale o Python 3.12 e as bibliotecas da seção Requisitos.
3. Instale o ffmpeg.
4. Compile os programas: rode `programas\Bolinhas\compilar.cmd` e `programas\SomTeclas\compilar.cmd`. Os `.exe` saem na mesma pasta.
5. Fundo: baixe o vídeo original da Pexels (link na tabela), salve como `fundo\congresso\original.mp4` (crie a pasta `congresso`), rode `python fundo\congresso.py` e siga o passo a passo de [docs/fundo.md](docs/fundo.md) para gerar `base.png` e `natural_longo.webm`.
6. Sons: `python sons\sons_mac.py`.
7. Cursor: baixe o apple_cursor, extraia em `cursor\cursor_baixado\x\` e rode `python cursor\cursor.py`.
8. Animações: `python ajustes\animacoes.py` liga as animações do Windows.
9. Tela de bloqueio (opcional, admin): `ajustes\unificar.ps1` pula a tela do relógio e abre direto a tela de senha. O script cria um ponto de restauração antes de alterar a política.
10. Monitor (opcional): `python programas\Monitor\monitor.py --minutos 60` grava `dados.csv` e `relatorio.md` na própria pasta.
11. Seelen (EXEMPLO: ajuste antes de usar): o `instalacao\instalar.py` precisa de `instalacao\ok.json` (programa para caminho do .exe), de uma pasta `instalacao\icones\` com PNGs e do código do monitor auxiliar passado em `--monitor`. Depois rode `python instalacao\instalar.py --monitor CODIGO`. Ele fecha o seelen-ui.exe antes de gravar.
12. Widgets: o widget de agenda lê `eventos.json`, gerado por `seelen\widgets\agenda\sincronizar.py`. Veja `docs/agenda-google.md`.

Para ligar tudo no login de outro usuário, `instalacao\ativar.ps1 -Origem CAMINHO_DO_PACOTE` (admin) copia um pacote montado. O pacote tem `Bolinhas\`, `SomTeclas\`, `Cursor\`, `Imagens\`, `seelen\`, `cursor.json` e `seelen-manifesto.txt`. `instalacao\montar.py` monta esse pacote a partir de uma conta já configurada. Os dois são EXEMPLO: ajuste antes de usar.

## Como usar

- Bolinhas: abra `Bolinhas.exe`. `--animar` força as animações mesmo com o efeito desligado no Windows; `--menu-desktop` deixa o menu do botão direito aparecer na área de trabalho.
- SomTeclas: abra `SomTeclas.exe`. O volume fica em `config.txt` (padrão 25). `SomTeclas.exe --volume N` grava outro valor.
- Gestos: abra `Gestos.exe`; `Gestos.exe --sair` encerra. Compile antes com `programas\Gestos\compilar.cmd`.
- Monitor: `monitor.py --minutos N` roda por N minutos (sem `--minutos`, roda até ser encerrado); `--sair` encerra a instância; `--teste` roda as verificações internas.
- Agenda: `python seelen\widgets\agenda\sincronizar.py` gera `eventos.json` a partir do endereço em `~\Agenda\endereco.txt`. O endereço nunca é impresso nem gravado no repositório.

## Como desfazer cada parte

- O que veio do `INSTALAR.cmd`: `INSTALAR.cmd -Desfazer`.
- Seelen: `python instalacao\instalar.py --desfazer` (restaura os arquivos salvos em `instalacao\antes\`).
- Sons: `python sons\sons_mac.py --desfazer`.
- Cursor: `python cursor\cursor.py --desfazer`.
- Animações: `python ajustes\animacoes.py --desfazer` desliga as animações; não restaura o valor anterior.
- Tela de bloqueio: `ajustes\unificar.ps1 -Desfazer` (admin).
- Vigia do Seelen: `ajustes\vigia-seelen.ps1 -Remover`.
- Limpeza do Windows: `ajustes\limpeza.ps1 -Desfazer` (admin); não reinstala os aplicativos removidos.
- Tampa: `ajustes\tampa.ps1 -Desfazer` (admin).
- Tema do Chrome: volte ao tema padrão em Configurações > Aparência.
- Pacote de login: `instalacao\ativar.ps1 -Desfazer` (admin) e `instalacao\desfazer.ps1` no usuário.
- Bolinhas, SomTeclas e monitor: feche o processo. O monitor também aceita `--sair`.
- Gestos: `Gestos.exe --sair` e apague o atalho de início, se criou.

## Estrutura de pastas

```
INSTALAR.cmd             instalador (instalar.ps1): detecta o computador
programas/Mac/           Mac.cs, Dock.cs, Barra.cs, compilar.cmd (barra, dock e calendário)
programas/Bolinhas/      Bolinhas.cs, compilar.cmd, manifest
programas/SomTeclas/     SomTeclas.cs, compilar.cmd, config.txt, sons/
programas/Monitor/       monitor.py
programas/Ventoinha/     ventoinha.py (alguns Lenovo), ThinkPad.cs (experimental)
programas/Gestos/        Gestos.cs, compilar.cmd (touchpads ELAN antigos)
seelen/tema/             tema CSS
seelen/widgets/          calendario, central, agenda, limites, consumo (fonte e pronto)
fundo/                   congresso.py, congresso_natural.py
sons/                    sons_mac.py
cursor/                  cursor.py
ajustes/                 animacoes.py, unificar.ps1, limpeza.ps1, tampa.ps1 e vigia-seelen.ps1 (opcionais)
chrome/                  tema-safari (opcional)
instalacao/              instalar.py, aplicar.ps1, desfazer.ps1, ativar.ps1, montar.py
docs/                    documentação detalhada
skills/                  skill opcional para IAs
```

## Limitações conhecidas

- Testado em um único computador. A ventoinha de ThinkPad não foi testada em nenhum.
- A aplicação em outros usuários é só simulada; não foi validada em outras contas.
- O Edge não é removido.
- A tela de senha não tem relógio. O `unificar.ps1` só pula a tela do relógio.
- Quando o vídeo do fundo repete, há um engasgo pequeno.
- `base.png` e `natural_longo.webm` vêm de comandos documentados em [docs/fundo.md](docs/fundo.md), não de um script.
- `curto.jpg` (imagem da tela de senha, usada por `aplicar.ps1` e `montar.py`) não tem origem documentada: nenhum script incluído o gera, e `instalar.py` não o usa. Confirme a origem antes de usar.
- As coordenadas do `congresso_natural.py` foram escolhidas para o vídeo da Pexels citado; outro vídeo exige ajustar.
- `sons_mac.py --desfazer` restaura os valores que existiam antes, mas não remove entradas que não existiam.
- `SomTeclas` só tem `tecla1.wav` e os dois sons graves; as outras `tecla2` a `tecla8` não estão no repositório, e cada ausência grava uma linha em `erro.log`.
- Os programas de instalação (`instalacao\`, `ajustes\unificar.ps1`) não foram testados em outras máquinas.

## Documentação

- [Barra e dock próprios](docs/mac.md)
- [Bolinhas](docs/bolinhas.md)
- [Seelen UI](docs/seelen.md)
- [Fundo do Congresso](docs/fundo.md)
- [Agenda do Google](docs/agenda-google.md)
- [Limites do Claude](docs/limites-claude.md)
- [Consumo](docs/consumo.md)
- [Notebook quente](docs/calor.md)
- [Gestos do touchpad](docs/gestos.md)
- [Tema do Chrome](docs/chrome.md)
- [Limpeza do Windows](docs/limpeza.md)
- [Problemas comuns](docs/problemas-comuns.md)

## Usando com ChatGPT, Claude ou outra IA

### Skill (opcional)

[`skills/windows-visual-mac/SKILL.md`](skills/windows-visual-mac/SKILL.md) ensina a IA a instalar, consertar, desfazer e modificar o projeto.

- **Claude Code:** copie a pasta `skills/windows-visual-mac` para `~/.claude/skills/`.
- **Outra IA que aceite skills no formato `SKILL.md`:** copie a mesma pasta para a pasta de skills dela.
- **Qualquer outra IA:** anexe o `SKILL.md` e o `llms.txt` à conversa, ou cole o texto deles.

### Sem a skill

Copie o bloco abaixo e cole na sua IA:

```text
Quero instalar o projeto windows-visual-mac no meu Windows 11. Antes de tudo, leia o README.pt-BR.md, o llms.txt e a pasta docs/ em https://github.com/gabrieliannini-cell/windows-visual-mac.
Depois, me pergunte a versão do Windows, quantos monitores eu tenho e a escala de cada um.
Guie a instalação um passo por vez, na ordem indicada no README.
Antes de cada script, explique o que ele altera (registro, Seelen, sons, cursor) e espere eu confirmar.
Sugira criar um ponto de restauração antes de começar.
Peça confirmação antes de qualquer passo que exija administrador.
Para cada parte instalada, mostre como desfazer.
Não execute nada por mim: só me diga o comando e o que esperar.
```

| Objetivo | Arquivo para ler |
|---|---|
| Entender o projeto e os riscos | [README.pt-BR.md](README.pt-BR.md) |
| Instalar do zero | [README.pt-BR.md](README.pt-BR.md), seção Instalação a partir do zero |
| Barra e dock próprios, instalador | [docs/mac.md](docs/mac.md) |
| Barra, dock e widgets no Seelen | [docs/seelen.md](docs/seelen.md) |
| Botões das janelas e efeito gênio | [docs/bolinhas.md](docs/bolinhas.md) |
| Fundo do Congresso | [docs/fundo.md](docs/fundo.md) |
| Agenda do Google | [docs/agenda-google.md](docs/agenda-google.md) |
| Notebook quente e ventoinha | [docs/calor.md](docs/calor.md) |
| Gestos do touchpad | [docs/gestos.md](docs/gestos.md) |
| Tema do Chrome | [docs/chrome.md](docs/chrome.md) |
| Limpeza do Windows | [docs/limpeza.md](docs/limpeza.md) |
| Erros comuns | [docs/problemas-comuns.md](docs/problemas-comuns.md) |
| Desfazer uma parte | [README.pt-BR.md](README.pt-BR.md), seção Como desfazer cada parte |

## Licença

[MIT](LICENSE): pode usar, editar e distribuir, mantendo o crédito. Vale para o código deste repositório; os materiais de terceiros seguem as licenças deles.

## Créditos

Veja a tabela de materiais de terceiros acima e `programas/SomTeclas/sons/CREDITOS.txt`.

## Contribuir

Gostou? Dê uma estrela, abra uma issue com o que não funcionou no seu computador e contribua com um pull request. Relatos de testes em outras máquinas são bem-vindos.
