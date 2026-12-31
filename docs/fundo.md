# Fundo animado

O [Visual Mac](mac.md) toca um vídeo seu como fundo: botão direito numa faixa vazia do dock, **Fundo animado…**. **Tirar fundo animado** remove. O caminho fica em `%LOCALAPPDATA%\VisualMac\fundo.txt`, então não mova o vídeo depois. O vídeo toca mudo, em laço, e pausa com a tela coberta, bloqueada ou suspensa.

Se o vídeo não aparecer, veja `mac.log`. Para testar um arquivo numa janela comum por 8 segundos: `& "$env:LOCALAPPDATA\VisualMac\Mac\Mac.exe" --fundo-teste CAMINHO`.

## Fundo do Congresso (opcional)

Dois scripts geram um vídeo do Congresso Nacional, em Brasília, desenhado para três monitores lado a lado. Eles ficam em `fundo/`. Várias telas não foram testadas com o Visual Mac.

## Material de terceiros

O vídeo não vem neste repositório.

- Autor: João Pavese.
- Página: https://www.pexels.com/video/brasilia-s-iconic-congress-building-reflecting-pool-30179035/
- Licença: Pexels.

## Passo a passo

1. Baixe o vídeo na página acima.
2. Crie a pasta `fundo/congresso/`, se ela não existir.
3. Salve o vídeo dentro dela com o nome `original.mp4`.
4. Instale as dependências (lista abaixo).
5. Rode `python fundo/congresso.py`.
6. Crie a imagem base, dentro de `fundo/congresso/`:
   `ffmpeg -ss 1 -i est.mp4 -frames:v 1 base.png`
7. Rode `python fundo/congresso_natural.py`.
8. Opcional: emende o vídeo natural (veja a seção própria).
9. No menu do dock, escolha `natural_longo.webm` (ou `natural3.webm`) em **Fundo animado…**.

## Dependências

- Python 3.12.
- `pip install numpy pillow`.
- ffmpeg com o filtro `vidstab` e o codificador `vp9_qsv` (Intel Quick Sync).
- Sem Intel Quick Sync: troque `vp9_qsv` por `libvpx-vp9` nas chamadas de codificação. Não testei essa troca.

## Ordem dos scripts e o que cada um gera

| Comando | Gera (em `fundo/congresso/`) |
|---|---|
| `congresso.py` | `t.trf` (dados de estabilização), `est.mp4` (vídeo estabilizado), `congresso3.webm` (loop para 3 monitores), `congresso.jpg` (primeiro quadro), `quadros2.png` (folha de contato) |
| `congresso_natural.py` | `natural3.webm` (fundo de 27 s, três cópias lado a lado), `natural.jpg` (quadro do meio) |
| `congresso_natural.py --prova` | `prova.png` e `prova1.png` (quadros de teste). Não gera o `.webm` e encerra logo. |

O `congresso_natural.py` precisa de `est.mp4` e de `base.png`. Por isso, rode o `congresso.py` antes e crie o `base.png` antes do script natural.

O script `--prova` imprime três números: a diferença entre quadros normais, a emenda do laço e a emenda da água. Use-o para conferir antes de gerar o vídeo final.

## A ideia, em linguagem simples

- **Prédio:** fica parado e nítido. A imagem base é mantida na região do prédio.
- **Água e bandeiras:** a água e a bandeira do mastro seguem sempre para a frente. O laço da água tem 9 s. No fim, 1,9 s de fusão suave volta ao início.
- **Nuvens:** o céu se desloca de lado, sem parar. São duas cópias do céu, defasadas em meio ciclo. Uma se mistura com a outra, então o movimento não tem salto. O ciclo completo tem 27 s.
- **Pessoas:** nas regiões de circulação, a mediana de vários quadros no tempo apaga quem anda.
- **Céu atrás do prédio:** é preenchido com borrões de várias escalas, sem riscos.

## Emendar o vídeo natural (6 vezes)

O vídeo `natural3.webm` tem 27 s. Observado na prática: com o vídeo curto havia um engasgo visível a cada repetição. Por isso, a emenda com seis cópias faz um vídeo longo, de cerca de 162 s.

1. Dentro de `fundo/congresso/`, crie `l.txt` com seis linhas iguais:
   ```
   file 'natural3.webm'
   ```
2. Rode, na mesma pasta:
   `ffmpeg -f concat -safe 0 -i l.txt -c copy natural_longo.webm`

## Máscaras feitas à mão

As máscaras são polígonos desenhados à mão, com coordenadas fixas no código (`FIXO`, `BAND`, `AGUA`, além das regiões de prédio, mastro, rampa e hall). Elas servem só para este vídeo. Outro vídeo exige refazê-las.

## Observações

- Os scripts trabalham na pasta `congresso/` ao lado deles.
- O `congresso_natural.py` espera pelo menos 261 quadros em `est.mp4`. Se o vídeo for mais curto, o script para num `assert`.
- Os dois scripts usam `creationflags=0x40` (prioridade ociosa do Windows). Fora do Windows, o Python deve recusar esse argumento. Não testei.
