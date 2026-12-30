---
name: windows-visual-mac
description: Instala, ajusta, conserta, desfaz ou modifica o projeto windows-visual-mac, que deixa o Windows 11 com cara de macOS (barra e dock próprios ou no Seelen UI 2.9, tema, widgets, fundo animado, cursor, sons, Bolinhas e SomTeclas). Use quando a pessoa citar o projeto, uma dessas partes ou quiser criar um widget nele.
---

# windows-visual-mac

Repositório: https://github.com/gabrieliannini-cell/windows-visual-mac

Este arquivo diz como trabalhar no projeto. Os fatos ficam nos documentos dele: leia o que a tarefa pede antes de responder e não complete de memória. Sem acesso aos arquivos, peça que a pessoa cole o documento.

| Tarefa | Leia |
|---|---|
| Visão geral, pastas e ordem de instalação | `llms.txt` |
| Instalar, requisitos, riscos, desfazer | `README.pt-BR.md` |
| Instalar pelo `INSTALAR.cmd`; barra e dock próprios | `docs/mac.md` |
| Barra, dock, tema e widgets no Seelen | `docs/seelen.md` |
| Botões das janelas e efeito gênio | `docs/bolinhas.md` |
| Fundo animado | `docs/fundo.md` |
| Agenda do Google | `docs/agenda-google.md` |
| Widget de limites do Claude | `docs/limites-claude.md` |
| Widget de CPU, GPU, memória e temperatura | `docs/consumo.md` |
| Notebook quente, frequência, ventoinha, tampa e hibernação | `docs/calor.md` |
| Gestos do touchpad | `docs/gestos.md` |
| Tema do Chrome | `docs/chrome.md` |
| Remover Xbox e Epic, telemetria, Windows Update | `docs/limpeza.md` |
| Algo deu errado | `docs/problemas-comuns.md` |

## Regras de segurança

1. Antes de cada script, diga o que ele altera (registro, Seelen, sons, cursor) e como desfazer. Espere a pessoa confirmar.
2. Peça confirmação à parte para o que exige administrador: `ajustes/unificar.ps1`, `ajustes/limpeza.ps1`, `ajustes/tampa.ps1`, `instalacao/ativar.ps1` e a ventoinha de ThinkPad, que instala um driver e é experimental. No `limpeza.ps1`, rode antes com `-Simular` e nunca inclua uma parte que a pessoa não pediu.
3. Sugira um ponto de restauração antes da primeira alteração.
4. Copie `settings.json` e os `state.yml` do Seelen antes de editar.
5. `instalar.py`, `montar.py` e `ativar.ps1` são exemplos: leia e ajuste os caminhos antes de rodar.
6. Avise antes de instalar o Bolinhas: Win+D passa a fechar a janela da frente, e a tecla Windows sozinha para de abrir o Iniciar (menos com `--menu-iniciar`, que o `INSTALAR.cmd` usa).
7. Nunca mostre nem publique o endereço iCal de `~\Agenda\endereco.txt`.
8. O projeto foi testado em um único computador. Não prometa que funciona em outro.

## Instalar

Para a maioria, basta o `INSTALAR.cmd` (`-Simular` antes, para ver o que ele faria). Barra própria e Seelen UI não rodam juntos. Para a instalação completa com o Seelen:

1. Pergunte a versão do Windows, quantos monitores há, a escala de cada um e quais partes a pessoa quer. Todas são opcionais.
2. Confira os requisitos só das partes escolhidas.
3. Siga a ordem do README.pt-BR.md, um passo por vez. Confira o resultado antes do próximo.
4. No fim, liste o que foi instalado e o comando para desfazer cada parte.

## Mexer no Seelen UI

- Pasta base: `%APPDATA%\com.seelen.seelen-ui`.
- `settings.json` é JSON: valide depois de editar. O Seelen regrava o arquivo e pode mudar a ordem das chaves.
- Para aplicar mudanças, reinicie com `slu restart`. A tela pisca por alguns segundos.
- `slu resource load widget PASTA` carrega um widget sem reiniciar, mas a barra de cima ou as docks podem sumir. Se acontecer, rode `slu restart`.
- `Failed to create webview` ou `CrashedOnCreation` em `%LOCALAPPDATA%\com.seelen.seelen-ui\logs\Seelen UI.log` indica que uma barra ou widget não abriu.

## Criar ou alterar um widget

Use `seelen/widgets/consumo` como modelo:

- `src/logica.js`: funções puras, sem Seelen, testadas por `teste.mjs`.
- `src/index.js`: desenha, posiciona e arrasta. Importa `@seelen-ui/lib`.
- `pronto/`: o que o Seelen carrega (`metadata.yml`, `index.html`, `index.css`, `index.js`). Não edite `pronto/index.js` à mão.
- Um widget não lê o sistema. Um programa Python grava um JSON em `data\gabriel-NOME\`, e o widget o lê com `SeelenCommand.ReadFile`.
- O programa grava em `.tmp` e troca com `os.replace`, para o widget nunca ler um arquivo pela metade.
- Dado ausente ou velho aparece como traço ou aviso, nunca como número antigo.

Depois de alterar o consumo:

```
node seelen/widgets/consumo/teste.mjs
node seelen/widgets/consumo/empacotar.mjs
python seelen/widgets/consumo/consumo.py --teste
```

## Estilo do projeto

- Textos, nomes de arquivos, comentários e commits em português do Brasil. `llms.txt` fica em inglês.
- Frases curtas e diretas. Diga o que não foi testado.
- Python com a biblioteca padrão sempre que der. Programas que ficam abertos aceitam `--sair` e `--teste` e têm uma só instância.
- Todo script que altera o sistema precisa de um jeito de desfazer, documentado no README.pt-BR.md.
- Não inclua vídeos, fontes, cursores nem ícones de terceiros. Indique onde baixar.
- Não inclua dados pessoais nem caminhos com nome de usuário.
- Registre a mudança no `CHANGELOG.md`, em "Não lançado". Se mudar pastas, requisitos ou comandos, atualize também `README.pt-BR.md`, `llms.txt` e este arquivo.
