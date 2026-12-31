# Versão para Ubuntu

![Área de trabalho no Ubuntu](imagens/ubuntu.png)

Para Ubuntu 24.04 ou mais novo, com GNOME (46 a 50). Não serve para Mint, Kubuntu e outros com ambiente diferente: o instalador avisa e para. Não pede senha de administrador.

## Instalação

```bash
bash linux/instalar.sh --simular   # só mostra o que faria
bash linux/instalar.sh             # pergunta cada parte
```

Depois, **saia da sessão e entre de novo**. `--sim` aceita tudo sem perguntar.

## O que muda

| No Windows | No Ubuntu |
|---|---|
| Dock | O dock do próprio Ubuntu: embaixo, centralizado e transparente |
| Bolinhas | Estilo para apps GTK 3 e GTK 4, com os botões à esquerda |
| Efeito gênio | Extensão do GNOME, até o ícone no dock |
| Calendário, consumo e limites do Claude | Extensão do GNOME, arrastáveis |
| Central de ajustes, menu Iniciar | Os do próprio GNOME (canto direito da barra e tecla Super) |
| Agenda em dia, semana e mês | Clique no calendário: abre o app Calendário do GNOME ou o site do Google |
| Sons | Os mesmos, sintetizados (precisa de `sudo apt install python3-numpy`) |
| Cursor | Baixe o `macOS` do [apple_cursor](https://github.com/ful1e5/apple_cursor/releases), extraia em `~/.local/share/icons/macOS` e rode o instalador |

Não têm versão para Linux: fundo em vídeo, SomTeclas, gestos, ventoinha, Monitor e a limpeza do Windows.

## Widgets

- **Consumo:** a temperatura vem do sensor da CPU. O uso da GPU só aparece em placas AMD; nas outras fica um traço.
- **Limites do Claude:** oferecido se existir `~/.claude.json`. Roda como serviço `visual-mac-limites` ([como funciona](limites-claude.md)).
- **Google Agenda:** oferecido se existir `~/Agenda/endereco.txt` ([como obter o endereço](agenda-google.md#como-obter-o-endereço-ical)). Sincroniza a cada hora.
- Os ícones da área de trabalho do Ubuntu cobrem os widgets e impedem clicar e arrastar. O instalador pergunta se pode desligá-los.

Para desligar uma parte da extensão, crie `~/.local/share/visual-mac/ajustes.txt` com `widgets=nao` ou `genio=nao` e entre de novo na sessão.

## Como desfazer

```bash
bash linux/instalar.sh --desfazer
```

Devolve os valores que estavam antes e apaga o que foi instalado. Se algo falhar, a cópia dos valores originais fica em `~/.local/share/visual-mac`; rode de novo.

## Limitações

- Testado só no Ubuntu 24.04 (GNOME 46), num ambiente virtual sem placa de vídeo. Não testado: computador real, GNOME 47 a 50, mais de um monitor, escala fracionada.
- Programas que desenham os próprios botões (Chrome, VS Code, alguns Snap e Flatpak) não ganham as bolinhas.

## Testes

`node linux/test_logica.mjs` e `bash linux/test_instalar.sh`.
