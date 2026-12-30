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
- Rode `python programas\Ventoinha\ventoinha.py verificar` primeiro. Ele só lê: mostra o modelo do notebook e diz se o driver responde, sem mexer na ventoinha.
- Se o driver responder, rode `python programas\Ventoinha\ventoinha.py teste`: a ventoinha deve acelerar por uns 8 segundos.
- `pythonw programas\Ventoinha\ventoinha.py` deixa o programa aberto. Ele liga o máximo a partir de 60 °C ou com uso alto e solta abaixo de 55 °C. As regras estão no começo do arquivo.
- A temperatura vem do log do ThrottleStop. Sem ele, o programa usa a frequência do processador.
- Para ficar sempre no máximo, crie um arquivo `SEMPRE-MAXIMO.txt` na pasta do programa. Apague para voltar ao automático.
- Para parar, encerre o `pythonw.exe` dele no Gerenciador de Tarefas. A ventoinha volta ao automático em seguida.

- Quando a tampa fecha, ou o Windows vai suspender ou hibernar, o programa solta a ventoinha na hora. Enquanto o notebook estiver ligado, quem decide a rotação é ele; ela só para de vez quando ele desliga.

**Limitação:** a rotação oscila a cada 8 segundos, mais ou menos. O modo do driver gira uns 9 segundos e para sozinho, então o programa precisa religá-lo antes. O notebook não informa a rotação, e o programa não sabe se a ventoinha está girando.

Protocolo: [Lenovo-Fan-Control](https://github.com/jiarandiana0307/Lenovo-Fan-Control) (MIT).

### E em ThinkPad?

O `ventoinha.py` não serve para ThinkPad. Para os modelos de 2008 a 2014 há o `ThinkPad.exe`, na mesma pasta. **É experimental: foi escrito a partir da documentação e nunca rodou em um ThinkPad de verdade.** Controlar a ventoinha por conta própria pode superaquecer o notebook.

- **Modelos aceitos:** T60, T61, T400 a T440 e T500 a T540 (e variantes `s`, `si`, `p`), W500 a W540 e W700, X60, X61, X200 a X240, R60, R61, R400, R500 e as linhas L410 a L430 e L510 a L530. Em qualquer outro, o programa se recusa a escrever.
- **Instalar:** pelo `INSTALAR.cmd`. Ele avisa dos riscos e pede que você digite SIM. Depois instala o [PawnIO](https://pawnio.eu), um driver de terceiros assinado, confere se a leitura faz sentido e testa a ventoinha por 8 segundos. Se a rotação não subir, para por aí. Precisa de administrador.
- **O que faz:** a partir de 65 °C usa o nível 7, o mais alto da escala normal, e solta abaixo de 58 °C. A partir de 80 °C, ou em qualquer erro de leitura, devolve o controle ao notebook.
- **Parar:** `ThinkPad.exe --sair`. `INSTALAR.cmd -Desfazer` remove o programa e a tarefa de início, e mostra como tirar o PawnIO.

Para ThinkPads mais novos existe outro projeto, o [TPFanCtrl2](https://github.com/Shuzhengz/TPFanCtrl2), que também não testei. Leia os avisos de lá antes.

Testou em um ThinkPad, ou rodou o `verificar` em outro Lenovo? [Abra uma issue](https://github.com/gabrieliannini-cell/windows-visual-mac/issues) com o modelo e o que apareceu.

## Fechar a tampa e hibernar

`ajustes/tampa.ps1` faz o notebook hibernar quando a tampa fecha, na tomada e na bateria. Ele salva o que está aberto no disco e desliga: a ventoinha para e a bateria quase não gasta. Ao ligar, tudo volta como estava.

Abra o PowerShell como administrador na pasta do projeto:

```
powershell -ExecutionPolicy Bypass -File .\ajustes\tampa.ps1 -Simular
powershell -ExecutionPolicy Bypass -File .\ajustes\tampa.ps1
```

O primeiro comando só mostra o que mudaria. Para desfazer, use `-Desfazer`.

- Vale também com monitor externo: se você usa o notebook fechado em uma mesa, não aplique.
- Vale para o plano de energia ativo. Se trocar de plano, rode de novo só depois de `-Desfazer`.
- Ligar a hibernação cria o arquivo `hiberfil.sys` no disco C:, que ocupa cerca de 40% da memória (8 GB em um notebook com 20 GB).
- Se a hibernação estava desligada, o script deixa a inicialização rápida desligada, para o resto continuar igual.
- Downloads e programas param enquanto o notebook está hibernado.
