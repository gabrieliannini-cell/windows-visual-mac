# windows-visual-mac

Deixa o Windows 11 com cara de macOS: barra, dock, calendário, widgets, central de ajustes, agenda, fundo animado, botões nas janelas, cursor, sons e alguns programas auxiliares.

![Área de trabalho](docs/imagens/area-de-trabalho.png)
![Dock](docs/imagens/dock.png)
![Central de ajustes](docs/imagens/central.png)
![Agenda](docs/imagens/agenda.png)
![Bolinhas](docs/imagens/bolinhas.png)

[English](README.md) · Instagram: [@windows.mac.look](https://www.instagram.com/windows.mac.look/)

![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
![Python](https://img.shields.io/badge/Python-opcional-3776AB)
![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.0-512BD4)

## Recursos

- 🍎 Barra superior, dock, menu Iniciar e janela de ajustes no estilo macOS, num programa só ([guia](docs/mac.md)).
- 🗓️ Calendário com os próximos eventos e agenda em dia, semana e mês ([guia](docs/agenda-google.md)).
- 🎛️ Central de ajustes: Wi-Fi, Bluetooth, brilho, volume, modo escuro, mídia, bateria e energia.
- 📈 Widget com os limites de uso do Claude ([guia](docs/limites-claude.md)).
- 🌡️ Widget pequeno com uso de CPU, GPU e memória, e a temperatura ([guia](docs/consumo.md)).
- 🏛️ Fundo animado com um vídeo seu, e scripts para montar o do Congresso Nacional ([guia](docs/fundo.md)).
- 🔴 Bolinhas: botões verde, amarelo e vermelho nas janelas, com efeito gênio ao minimizar.
- ⌨️ SomTeclas: som de digitação.
- 🖱️ Cursor e sons no estilo macOS.
- 📊 Monitor de CPU e GPU em Python.
- 🌐 Tema do Chrome com cores inspiradas no Safari ([guia](docs/chrome.md)).
- 🧹 Limpeza opcional do Windows: Xbox, Epic, telemetria e Windows Update ([guia](docs/limpeza.md)).
- 🌀 Controle da ventoinha para alguns notebooks Lenovo, com suporte experimental a ThinkPads de 2008 a 2014, e dicas para baixar o calor ([guia](docs/calor.md)).
- 💤 Fechar a tampa hiberna o notebook ([guia](docs/calor.md#fechar-a-tampa-e-hibernar)).
- 👆 Gestos de quatro dedos para touchpads ELAN antigos, que não são "de precisão" ([guia](docs/gestos.md)).

Este projeto não tem vínculo com a Apple, a Microsoft nem o Seelen UI. O visual é inspirado no tema feito antes para o Seelen UI, sem código dele.

## Materiais de terceiros

O repositório inclui a fonte Inter e o som de teclado. Não distribui vídeos, ícones de marcas nem cursores de terceiros: baixe cada um na fonte indicada.

| Material | Autor | Licença | Link | Onde fica |
|---|---|---|---|---|
| Fonte Inter, renomeada como "Inter Mac" | Rasmus Andersson (rsms) | [SIL OFL 1.1](programas/Mac/fontes/OFL.txt) | https://github.com/rsms/inter | já incluída em `programas/Mac/fontes/` |
| Som de teclado | C40115 (Wikimedia Commons) | CC BY 4.0 | link em `programas/SomTeclas/sons/CREDITOS.txt` | já incluído em `programas/SomTeclas/sons/` |
| Vídeo do Congresso (original.mp4) | João Pavese (Pexels 30179035) | Licença Pexels: não permite redistribuir em plataformas de vídeo ou papel de parede | https://www.pexels.com/video/brasilia-s-iconic-congress-building-reflecting-pool-30179035/ | salvar em `fundo/congresso/original.mp4` |
| apple_cursor v2.0.1 | ful1e5 | GPL-3.0 | https://github.com/ful1e5/apple_cursor/releases | extrair em `cursor/cursor_baixado/x/` |
| PawnIO e módulo LpcACPIEC (só ThinkPad) | namazso | conferir no repositório | https://pawnio.eu | o `INSTALAR.cmd` baixa e confere |
| ffmpeg | projeto ffmpeg | conferir na distribuição usada | https://ffmpeg.org | instalar e deixar no PATH |

## Aviso importante

- Mexe no registro do usuário (cursor, sons, animações, modo escuro) e cria atalhos na pasta Inicializar.
- Esconde a barra de tarefas do Windows enquanto o programa está aberto.
- Alguns passos exigem administrador: `ajustes/unificar.ps1`, `ajustes/limpeza.ps1`, `ajustes/tampa.ps1` e a ventoinha de ThinkPad.
- Com as Bolinhas, Win+D fecha a janela da frente quando ela tem bolinhas, em vez de mostrar a área de trabalho.
- Bolinhas aberto sem `--menu-iniciar` desativa a tecla Windows sozinha. O `INSTALAR.cmd` usa `--menu-iniciar`. Com o Visual Mac aberto, ela abre o menu Iniciar dele nos dois casos.
- Teste em um backup ou em uma conta de teste antes de usar no seu dia a dia.

## Ubuntu

Existe uma versão para Ubuntu 24.04 ou mais novo, com GNOME: [guia](docs/linux.md). O resto deste arquivo é sobre o Windows.

## Requisitos

- Windows 11 (testado em Windows 11 Home).
- Para a barra, o dock, as Bolinhas e os gestos, mais nada: eles compilam com o `csc.exe` do .NET Framework 4.0, que já vem no Windows.
- Python 3 para os widgets de consumo, limites e Google Agenda (o de python.org, não o da Microsoft Store), a ventoinha de Lenovo que não é ThinkPad e os scripts manuais.
- Para os scripts do fundo do Congresso: `pip install numpy pillow` e ffmpeg com o filtro `vidstab` e o codificador `vp9_qsv` (GPU Intel com Quick Sync; em outras máquinas é preciso outro codificador). `numpy` também é usado por `sons_mac.py`.

## Instalação

1. [Baixe este projeto](https://github.com/gabrieliannini-cell/windows-visual-mac/archive/refs/heads/main.zip) e extraia.
2. Dê dois cliques em `INSTALAR.cmd`.

Ele detecta o computador, pergunta se está certo e oferece só o que serve: barra, dock, calendário, agenda e central; Bolinhas; gestos para touchpad ELAN antigo; os widgets; ventoinha para alguns Lenovo. Nada é instalado sem você responder. `INSTALAR.cmd -Simular` só mostra o que faria, e `INSTALAR.cmd -Desfazer` remove. Veja o [guia](docs/mac.md).

Vem da 2.0.0? Veja [como atualizar](docs/mac.md#vindo-da-versão-200-ou-anterior). A opção com o Seelen UI continua só na [versão 2.0.0](https://github.com/gabrieliannini-cell/windows-visual-mac/releases/tag/v2.0.0).

## Partes manuais

O `INSTALAR.cmd` não instala estas.

1. SomTeclas: rode `programas\SomTeclas\compilar.cmd`.
2. Fundo do Congresso: siga [docs/fundo.md](docs/fundo.md).
3. Sons: `python sons\sons_mac.py`.
4. Cursor: baixe o apple_cursor, extraia em `cursor\cursor_baixado\x\` e rode `python cursor\cursor.py`.
5. Animações: `python ajustes\animacoes.py` liga as animações do Windows.
6. Tela de bloqueio (admin): `ajustes\unificar.ps1` pula a tela do relógio e abre direto a tela de senha. O script cria um ponto de restauração antes de alterar a política.
7. Monitor: `python programas\Monitor\monitor.py --minutos 60` grava `dados.csv` e `relatorio.md` na própria pasta.

## Como usar

- Visual Mac: veja o [guia](docs/mac.md). Para sair: botão direito numa faixa vazia do dock > **Sair do Visual Mac**.
- Bolinhas: abra `Bolinhas.exe`. `--animar` força as animações mesmo com o efeito desligado no Windows; `--menu-desktop` deixa o menu do botão direito aparecer na área de trabalho.
- SomTeclas: abra `SomTeclas.exe`. O volume fica em `config.txt` (padrão 25). `SomTeclas.exe --volume N` grava outro valor.
- Gestos: abra `Gestos.exe`; `Gestos.exe --sair` encerra.
- Monitor: `monitor.py --minutos N` roda por N minutos (sem `--minutos`, roda até ser encerrado); `--sair` encerra a instância; `--teste` roda as verificações internas.

## Como desfazer cada parte

- O que veio do `INSTALAR.cmd`: `INSTALAR.cmd -Desfazer`.
- Sons: `python sons\sons_mac.py --desfazer`.
- Cursor: `python cursor\cursor.py --desfazer`.
- Animações: `python ajustes\animacoes.py --desfazer` desliga as animações; não restaura o valor anterior.
- Tela de bloqueio: `ajustes\unificar.ps1 -Desfazer` (admin).
- Limpeza do Windows: `ajustes\limpeza.ps1 -Desfazer` (admin); não reinstala os aplicativos removidos.
- Tampa: `ajustes\tampa.ps1 -Desfazer` (admin).
- Tema do Chrome: volte ao tema padrão em Configurações > Aparência.
- Bolinhas, SomTeclas e monitor abertos à mão: feche o processo. O monitor também aceita `--sair`.
- Gestos: `Gestos.exe --sair` e apague o atalho de início, se criou.

## Estrutura de pastas

```
INSTALAR.cmd             instalador (instalar.ps1): detecta o computador
programas/Mac/           barra, dock, menu Iniciar, ajustes, calendário, widgets, central, agenda, fundo; fontes/
programas/Dados/         consumo.py, limites.py, sincronizar.py (alimentam os widgets)
programas/Bolinhas/      Bolinhas.cs, compilar.cmd, manifest
programas/SomTeclas/     SomTeclas.cs, compilar.cmd, config.txt, sons/
programas/Monitor/       monitor.py
programas/Ventoinha/     ventoinha.py (alguns Lenovo), ThinkPad.cs (experimental)
programas/Gestos/        Gestos.cs, compilar.cmd (touchpads ELAN antigos)
fundo/                   congresso.py, congresso_natural.py
sons/                    sons_mac.py
cursor/                  cursor.py
ajustes/                 animacoes.py, unificar.ps1, limpeza.ps1 e tampa.ps1 (opcionais)
chrome/                  tema-safari (opcional)
docs/                    documentação detalhada
skills/                  skill opcional para IAs
```

## Limitações conhecidas

- Testado em um único computador. A ventoinha de ThinkPad não foi testada em nenhum.
- Não testado: várias telas, reinício do Windows com a versão nova, mudar brilho, volume, Wi-Fi e Bluetooth pela central, botões de energia, reordenar o dock.
- Barra e dock aparecem só no monitor principal. O dock não tem contador de notificações.
- Luz noturna, Não perturbe e Ponto de acesso só abrem as Configurações. Não há modo de energia.
- O Edge não é removido.
- A tela de senha não tem relógio. O `unificar.ps1` só pula a tela do relógio.
- `base.png` e `natural_longo.webm` vêm de comandos documentados em [docs/fundo.md](docs/fundo.md), não de um script.
- As coordenadas do `congresso_natural.py` foram escolhidas para o vídeo da Pexels citado; outro vídeo exige ajustar.
- `sons_mac.py --desfazer` restaura os valores que existiam antes, mas não remove entradas que não existiam.
- `SomTeclas` só tem `tecla1.wav` e os dois sons graves; as outras `tecla2` a `tecla8` não estão no repositório, e cada ausência grava uma linha em `erro.log`.
- `ajustes\unificar.ps1` não foi testado em outras máquinas.

## Documentação

- [Guia do Visual Mac](docs/mac.md)
- [Versão para Ubuntu](docs/linux.md)
- [Bolinhas](docs/bolinhas.md)
- [Fundo animado](docs/fundo.md)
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
Antes de cada script, explique o que ele altera (registro, barra de tarefas, sons, cursor) e espere eu confirmar.
Sugira criar um ponto de restauração antes de começar.
Peça confirmação antes de qualquer passo que exija administrador.
Para cada parte instalada, mostre como desfazer.
Não execute nada por mim: só me diga o comando e o que esperar.
```

| Objetivo | Arquivo para ler |
|---|---|
| Entender o projeto e os riscos | [README.pt-BR.md](README.pt-BR.md) |
| Instalar e usar | [docs/mac.md](docs/mac.md) |
| Botões das janelas e efeito gênio | [docs/bolinhas.md](docs/bolinhas.md) |
| Fundo animado | [docs/fundo.md](docs/fundo.md) |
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

Gostou? Dê uma estrela, abra uma issue com o que não funcionou no seu computador e contribua com um pull request. Relatos de testes em outras máquinas são bem-vindos. Sugestões também podem ir nos comentários [deste post do Instagram](https://www.instagram.com/p/DhmIGEciI8h/).
