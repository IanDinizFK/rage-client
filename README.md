# RAGE CLIENT

Otimizador de FPS para CS2, de código aberto. Um só `.exe`, sem internet, sem conta e sem serviço instalado.

1. Baixe `RageClient.exe` em [Releases](https://github.com/IanDinizFK/rage-client/releases/latest) e abra (pede permissão de administrador).
2. **Raio-X do PC** confere monitor, memória, placa, driver e o que a FACEIT exige. Só lê, não muda nada.
3. **Medir FPS** roda o mapa de teste com e sem otimização. **Uma por uma** testa cada otimização sozinha e mostra o que ajuda no seu PC. **Tela e Windows** faz o mesmo com o modo de tela e com ajustes que outros otimizadores usam.
4. **Otimizações, Só durante o jogo** tem o que entra e sai com o CS2.
5. **Otimizações, Fixas no Windows** tem os ajustes que ficam ligados até você desfazer. Alguns pedem reinício. O app pode medir antes e depois, para você saber se valeu.
6. **Jogar** aplica as otimizações e abre o CS2. Ali você também escolhe os gráficos, o modo de tela (tela cheia ou 4:3 esticada) e a vibrance, só enquanto joga. No FACEIT, escolha FACEIT, clique em Preparar e abra o jogo.
7. Deixe a janela aberta. Ao fechar o jogo, o que entrou com ele é desfeito, e a partida aparece em **Medir FPS, Partidas**: FPS, 1% pior, engasgos e o provável culpado.

Se o PC desligar no meio, a próxima abertura desfaz o que ficou. **Desfazer tudo** faz o mesmo na mão. Os ajustes em **Fixas no Windows** têm o próprio botão **Desfazer**: use antes de apagar o app.

## O que ele não faz

- Não grava na BIOS, não instala driver e não desliga Defender, Windows Update nem VBS.
- A única proteção que dá para desligar é a integridade da memória, em **Fixas no Windows**. Vem sempre desmarcada e com aviso: ela protege contra vírus que atacam o núcleo do Windows, e a FACEIT pode exigir que esteja ligada.
- Não injeta nada no CS2 nem lê a memória dele. Fora do modo FACEIT, define em quais núcleos o jogo roda. No modo FACEIT, não toca no processo do jogo.
- Não envia dados e não recebe comandos da internet.

## Como a medição decide

Cada otimização roda entre duas corridas sem nada e é comparada com a média delas. A margem sai da variação dessas corridas sem nada entre si (95%), e nunca é menor que 1,5% no FPS médio e 3% no 1% pior. Dentro da margem, o resultado é "Sem diferença".

## Como a partida é medida

O app lê os avisos que o Windows já gera a cada quadro desenhado (ETW, provedor DXGI), filtrados pelo CS2. Não abre o processo do jogo para isso, e fica desligado no modo FACEIT.
Menu, carregamento e o tempo fora do jogo não contam. Um engasgo é um quadro bem mais lento que o ritmo do momento, comparado com o Hz do monitor. O suspeito é o programa que gastou mais CPU nesses segundos: é um indício, não uma prova.

## Compilar

O visual e as regras de movimento estão em [docs/DESIGN.md](docs/DESIGN.md).

`powershell -ExecutionPolicy Bypass -File build.ps1`. Usa o compilador C# que já vem no Windows.

Testes: compile `src/Core.cs`, `src/Checkup.cs`, `src/Frames.cs`, `src/Deep.cs`, `src/Export.cs` e `tests/Tests.cs` com o `csc.exe` e passe `tests/oracle.txt` como argumento. `tests/ExportTests.cs` compila do mesmo jeito e testa o arquivo exportado.

## Ajude com os dados do seu PC

Em **Medir FPS**, **Exportar dados do teste** salva um arquivo com os resultados, as peças e a configuração. Nada é enviado sozinho: você lê, salva e manda se quiser. O que entra e o que nunca entra está em [docs/DADOS-EXPORTADOS.md](docs/DADOS-EXPORTADOS.md).

## Licença

[GPL-3.0](LICENSE). Fontes Big Shoulders Display e Archivo, licença OFL em `assets/fonts`.
O que foi descoberto no CS Client: [docs/ENGENHARIA-REVERSA.md](docs/ENGENHARIA-REVERSA.md)
