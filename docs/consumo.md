# Widget "Consumo"

Uma faixa pequena com o uso de CPU, GPU e memória e a temperatura. Uso fica laranja a partir de 75% e vermelho a partir de 90%; temperatura, a partir de 80° e 95°. Pode ser arrastado e lembra a posição.

## Requisitos

- A barra do [Visual Mac](mac.md) e Python 3 de python.org (o da Microsoft Store não serve).
- Para a temperatura: ThrottleStop aberto, instalado pelo winget, com a caixa "Log File" marcada. Sem ele aparece um traço.

## Instalação

Rode o `INSTALAR.cmd` e aceite o widget de uso de CPU, GPU e memória. Ele copia `programas/Dados/consumo.py` para `%LOCALAPPDATA%\VisualMac\Consumo`, cria um atalho na pasta Inicializar e abre o script.

## Como funciona

`consumo.py` lê os contadores do Windows a cada 3 segundos e grava `%LOCALAPPDATA%\VisualMac\dados\consumo.json`. A GPU mostra o motor mais ocupado. A temperatura é a média das últimas 10 leituras do log do ThrottleStop, que é gravado a cada 60 segundos.

A temperatura é a do processador. Só vale também para a GPU quando ela é integrada, no mesmo chip.

## Se aparecerem só traços

O `consumo.py` parou (o dado tem mais de 30 segundos). Abra de novo pelo atalho `Visual Mac - Consumo` da pasta Inicializar.

## Como desfazer

`INSTALAR.cmd -Desfazer` remove tudo o que foi instalado. Para tirar só este widget: rode `python "$env:LOCALAPPDATA\VisualMac\Consumo\consumo.py" --sair`, apague o atalho e o arquivo `dados\consumo.json`.
