# Widget "Consumo"

Uma faixa pequena com o uso de CPU, GPU e memória e a temperatura. Uso fica laranja a partir de 75% e vermelho a partir de 90%; temperatura, a partir de 80° e 95°. Pode ser arrastado e lembra a posição.

## Requisitos

- Python 3.12 e Seelen UI 2.9.
- Para a temperatura: ThrottleStop aberto, instalado pelo winget, com a caixa "Log File" marcada. Sem ele aparece um traço.

## Instalação

1. Copie `seelen/widgets/consumo/pronto` para `%APPDATA%\com.seelen.seelen-ui\widgets\consumo`.
2. Em `settings.json`, dentro de `byWidget`, adicione `"@gabriel/consumo": {"enabled": true}`.
3. Rode `pythonw seelen\widgets\consumo\consumo.py`. Para iniciar com o Windows, crie um atalho dele na pasta Inicializar.
4. Reinicie o Seelen UI com `slu restart`.

## Como funciona

`consumo.py` lê os contadores do Windows a cada 3 segundos e grava `consumo.json` na pasta de dados do widget. A GPU mostra o motor mais ocupado. A temperatura é a média das últimas 10 leituras do log do ThrottleStop, que é gravado a cada 60 segundos.

A temperatura é a do processador. Só vale também para a GPU quando ela é integrada, no mesmo chip.

## Se aparecerem só traços

O `consumo.py` parou. Abra de novo pelo atalho da pasta Inicializar. Se ele foi aberto por outro aplicativo, como o de uma IA, pode fechar quando esse aplicativo for atualizado.

## Como desfazer

Rode `python consumo.py --sair`, apague o atalho e a pasta do widget e tire a entrada do `settings.json`.
