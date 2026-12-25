# Tema do Chrome no estilo Safari

Um tema escuro com cores inspiradas no Safari. Muda as cores das abas, da barra e da nova guia. Não muda o formato das abas nem dos botões.

O Chrome aceita empacotar o tema, mas ele ainda não foi conferido em uso.

## Instalação

1. Copie a pasta `chrome/tema-safari` para um lugar fixo. O Chrome usa os arquivos dela, então não a apague depois.
2. Abra `chrome://extensions` e ligue o **Modo do desenvolvedor**.
3. Clique em **Carregar sem compactação** e escolha a pasta.
4. Se quiser, esconda a barra de favoritos com Ctrl+Shift+B.

## Imagem na nova guia (opcional)

Ponha um `fundo.png` seu na pasta e acrescente dentro de `"theme"`, no `manifest.json`:

```json
"images": { "theme_ntp_background": "fundo.png" },
```

Depois clique em atualizar em `chrome://extensions`.

## Como desfazer

Em Configurações > Aparência, volte ao tema padrão.
