# Bolinhas e SomTeclas

Dois programas para Windows, escritos em C#. Não têm instalador. Cada um compila sozinho com o `csc` do .NET Framework 4.0, que já vem no Windows.

- **Bolinhas**: botões estilo macOS sobre os botões de fechar, minimizar e maximizar das janelas.
- **SomTeclas**: um clique suave a cada tecla digitada.

---

## Bolinhas

### O que faz

- Desenha três bolinhas sobre os botões nativos de cada janela.
- Vermelha: fecha a janela.
- Amarela: minimiza a janela.
- Verde: maximiza ou restaura a janela.
- Com foco, as bolinhas têm cor. Sem foco, ficam cinzas. Ao passar o mouse, mostram X, traço ou cruz.
- Vermelha e amarela usam o efeito gênio. A verde age na hora.
- Win+D fecha a janela da frente, se ela tiver bolinhas. Usa o efeito gênio.
- ESC pressionado duas vezes em até 400 ms restaura uma janela maximizada.
- A tecla Windows sozinha não abre o menu Iniciar do Windows. Com o [Visual Mac](mac.md) aberto, ela abre o menu dele.
- Com a área de trabalho sem ícones, o botão direito não abre menu de contexto.

### Efeito gênio com Direct3D 11

- Usa Direct3D 11 e DirectComposition. Os shaders são compilados na hora com `d3dcompiler_47.dll`.
- A animação dura 420 ms. A janela vai até a base central da tela e volta na restauração.
- Só anima se o Windows tiver "efeitos de animação" ligado. Use `--animar` para forçar.
- Se a GPU falhar, ou a captura passar de 400 ms, a ação acontece sem animação.
- Guarda as 4 últimas janelas para restaurar com animação. As outras voltam sem animação.

### Memória

Medido no computador do autor, com uma janela de teste de 1200 × 700 em tela Full HD; em outra máquina o número muda.

| Situação | Memória privada |
|---|--:|
| Logo depois de animar | 74 MB |
| Parado há mais de 10 s | 36 MB |

Depois de 10 segundos sem animação, o programa solta os buffers de vídeo da tela e os recria na animação seguinte. As cópias das janelas minimizadas (até 4) continuam guardadas, então com janelas minimizadas o número é maior.

### Limitações visíveis no código

- Não desenha bolinhas em processos elevados (como administrador). O motivo registrado é "elevado".
- Não desenha em processos que não consegue abrir ("processo inacessível") nem em janelas em tela cheia.
- Ignora janelas de ferramenta, área de trabalho, barra de tarefas e o próprio Bolinhas.
- Win+D usa `RegisterHotKey`. Se o Windows já usar a combinação, o programa tenta de novo a cada 5 s.
- O código não lê nenhuma chave de registro.
- Nas janelas que o Visual Mac deixa translúcidas, os botões do Windows são escondidos. Se o Bolinhas for encerrado à força, essas janelas ficam sem botões até ele abrir de novo.

### Como compilar

Na pasta `programas\Bolinhas`, rode `compilar.cmd`. Ele executa:

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /platform:anycpu /optimize+ /win32manifest:Bolinhas.manifest /r:System.Drawing.dll /out:Bolinhas.exe Bolinhas.cs
```

O arquivo `Bolinhas.manifest` precisa estar na mesma pasta. O resultado é `Bolinhas.exe`.

### Opções de linha de comando

- Sem opção: inicia. Se já houver uma instância, sai sem fazer nada.
- `--sair`: encerra a instância em execução. Sai com código 1 se nenhuma estiver rodando.
- `--listar`: lista as janelas encontradas, com método de leitura, área e motivo de pulo. Grava `listar.txt` na pasta do programa e mostra no console.
- `--teste`: roda um autoteste de lógica, sem criar janelas. O código de saída é o número de falhas.
- `--animar`: usa o efeito gênio mesmo com animações do Windows desligadas.
- `--menu-desktop`: deixa o menu de contexto da área de trabalho funcionar.
- `--menu-iniciar`: a tecla Windows sozinha volta a abrir o menu Iniciar.
- `--so PID`: desenha bolinhas só para o processo com esse PID. Também desliga a área de trabalho e a tecla Windows. Serve para testes.

### Como fechar

```
Bolinhas.exe --sair
```

A instância restaura as janelas que estavam em efeito gênio, remove as bolinhas e encerra. Erros vão para `erro.log`, na pasta do programa.

---

## SomTeclas

### O que faz

- Toca um clique suave a cada tecla pressionada, em qualquer janela.
- Espaço, Enter, Backspace e Delete usam os sons graves (`grande1`, `grande2`).
- As demais teclas usam um dos oito sons normais (`tecla1` a `tecla8`).
- Cada toque sorteia um som e uma variação: tom de ±4% e volume de ±8%. O mesmo par não se repete seguido.
- Tecla segurada não repete o som. Abre o áudio no primeiro toque e fecha após 3 s sem teclas.
- Se os buffers de áudio estiverem cheios, o clique é descartado.
- Privacidade (comentário do código): não grava, não registra e não envia teclas. Usa só se a tecla foi pressionada, se é repetição e a categoria do som.

### Sons e volume

- Os sons ficam em `sons\` e são WAV PCM 16 bits mono.
- O volume fica em `config.txt`, no formato `volume=N`, com N de 0 a 100.
- Sem arquivo ou com valor inválido, o volume é 25. Volume 0 desliga o som.
- O programa só relê o `config.txt` ao iniciar ou com `--volume`. Editar o arquivo com o programa aberto não tem efeito imediato.

### Opções de linha de comando

- Sem opção: inicia. Se já houver uma instância, sai sem fazer nada.
- `--sair`: encerra a instância em execução.
- `--volume N`: grava `volume=N` em `config.txt` e avisa a instância para reler. N precisa estar entre 0 e 100. Fora disso, sai com código 1 e não grava.
- `--testar`: gera `teste.wav` na pasta do programa, com cliques e pausas. Não toca som.

### Como fechar

```
SomTeclas.exe --sair
```

### Como compilar

Na pasta `programas\SomTeclas`, rode `compilar.cmd`. Ele executa:

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize /out:SomTeclas.exe SomTeclas.cs
```

O resultado é `SomTeclas.exe`, na mesma pasta.

### Créditos dos sons

- Arquivo original: "Typing on Keychron V1 Ultra (Red Linear Switch).wav".
- Autor: C40115, Wikimedia Commons.
- Licença: CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/).
- Original: https://commons.wikimedia.org/wiki/File:Typing_on_Keychron_V1_Ultra_(Red_Linear_Switch).wav
- Alterações: recorte de 100 ms em cada toque, filtro passa-altas de 120 Hz, filtro passa-baixas de 7 kHz, fades, normalização de volume e de pico.
