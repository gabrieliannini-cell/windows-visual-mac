# Widget "Limites do Claude"

![Widget](imagens/limites.png)

Mostra quanto já foi usado da sessão de 5 horas e da semana, e quando cada limite renova. A barra fica laranja a partir de 75% e vermelha a partir de 90%. Pode ser arrastado, como o calendário.

## Requisitos

- Claude Code instalado e conectado a um plano com limites (testado no Pro).
- Python 3.12 e Seelen UI 2.9.

## Instalação

1. Copie `seelen/widgets/limites/pronto` para `%APPDATA%\com.seelen.seelen-ui\widgets\limites`.
2. Em `settings.json`, dentro de `byWidget`, adicione `"@gabriel/limites": {"enabled": true}` e reinicie o Seelen UI.
3. Rode `pythonw seelen\widgets\limites\limites.py`. Para iniciar com o Windows, crie um atalho dele na pasta Inicializar.

## Como funciona

`limites.py` roda `claude -p "/usage"` a cada 5 minutos. Nos testes, o comando custou 0 e não gastou o limite. Se algum dia ele indicar custo, o programa para sozinho. Depois, lê só os percentuais e horários do cache local do Claude Code (`~/.claude.json`) e grava `limites.json` na pasta de dados do widget. Não lê senha nem token.

Esse cache é interno do Claude Code e pode mudar em uma atualização. Se isso acontecer, o widget avisa "Desatualizado".

No Git Bash, `/usage` vira um caminho de pasta e o comando passa a gastar uso. Teste pelo PowerShell.

## Como desfazer

Rode `python limites.py --sair`, apague o atalho e a pasta do widget e tire a entrada do `settings.json`.
