# Notebook quente

O que baixou a temperatura no computador do autor: um IdeaPad S145-15IIL (i7-1065G7, vídeo integrado) com dois monitores ligados por adaptador USB. Os outros programas continuaram abertos, e cada medida durou cerca de um minuto. Em outra máquina o resultado muda.

| Situação | Temperatura média | Potência | GPU |
|---|--:|--:|--:|
| Fundo animado, até 3,5 GHz | 96 °C | 30,5 W | 62% |
| Fundo parado, até 3,5 GHz | 93 °C | 27,8 W | 35% |
| Fundo parado, até 2,4 GHz | 71 °C | 13,8 W | não medida |

O fundo animado com 2,4 GHz não foi medido.

## Limitar a frequência

Vale para o plano de energia ativo e, neste exemplo, só na tomada. Tarefas pesadas ficam mais lentas.

```
powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCFREQMAX 2400
powercfg /setactive SCHEME_CURRENT
```

Para desfazer, repita com `0` no lugar de `2400`. Para a bateria, use `/setdcvalueindex`.

## Usar o fundo parado

1. Na pasta `%APPDATA%\com.seelen.seelen-ui\wallpapers\congresso`, guarde uma cópia do `metadata.yml`.
2. Tire um quadro do vídeo: `ffmpeg -ss 5 -i natural_longo.webm -frames:v 1 -q:v 2 parado.jpg`.
3. No `metadata.yml`, troque a tag `<video ...></video>` por `<img alt="" src="...parado.jpg">`, com o mesmo endereço, e no `css` troque `video` por `img`.
4. Rode `slu restart`.

Para desfazer, volte a cópia e rode `slu restart` de novo.

## Ventoinha no máximo (alguns Lenovo)

`programas/Ventoinha/ventoinha.py` controla a ventoinha pela função "limpeza de poeira" do driver da Lenovo. Só foi testado no notebook acima.

- Precisa do driver "Lenovo ACPI-Compliant Virtual Power Controller".
- Rode `python programas\Ventoinha\ventoinha.py teste` antes: a ventoinha acelera por uns 8 segundos.
- `pythonw programas\Ventoinha\ventoinha.py` deixa o programa aberto. Ele liga o máximo a partir de 60 °C ou com uso alto e solta abaixo de 55 °C. As regras estão no começo do arquivo.
- A temperatura vem do log do ThrottleStop. Sem ele, o programa usa a frequência do processador.
- Para ficar sempre no máximo, crie um arquivo `SEMPRE-MAXIMO.txt` na pasta do programa. Apague para voltar ao automático.
- Para parar, encerre o `pythonw.exe` dele no Gerenciador de Tarefas. A ventoinha volta ao automático em seguida.

**Limitação:** a rotação oscila a cada 8 segundos, mais ou menos. O modo do driver gira uns 9 segundos e para sozinho, então o programa precisa religá-lo antes. O notebook não informa a rotação, e o programa não sabe se a ventoinha está girando.

Protocolo: [Lenovo-Fan-Control](https://github.com/jiarandiana0307/Lenovo-Fan-Control) (MIT).
