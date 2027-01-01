# RAGE CLIENT

Otimizador de FPS para CS2, de código aberto. Um só `.exe`, sem conta e sem serviço instalado.

1. Baixe `RageClient.exe` em [Releases](https://github.com/IanDinizFK/rage-client/releases/latest) e abra (pede permissão de administrador).
2. **Raio-X do PC** confere monitor, memória, placa, driver e o que a FACEIT exige. Só lê, não muda nada.
3. **Medir FPS, Achar o melhor** testa cada otimização sozinha e mostra o que ajuda no seu PC. Leva uns 40 minutos, e basta uma vez.
4. No fim, clique em **Usar o melhor**. O app mostra o que vai ligar e desligar, e só muda depois do seu sim. O teste sozinho não muda nada.
5. **Jogar** aplica as otimizações e abre o CS2. O aviso no alto da página diz se você já está usando o melhor. No FACEIT, escolha FACEIT, clique em Preparar e abra o jogo.
6. Deixe a janela aberta. Ao fechar o jogo, o que entrou com ele é desfeito, e a partida aparece em **Medir FPS, Minhas partidas**: FPS, 1% pior, engasgos e o provável culpado.

Não quer testar agora? Pode jogar assim mesmo: as recomendadas já vêm ligadas.

### Treinar

Escolha e clique em **Treinar**. O CS2 abre já pronto, com as suas otimizações.

- **Mira e prefire:** mapas da Oficina da Steam, feitos pela comunidade, e rotinas com o tempo de cada um. Se faltar o mapa, o app abre a página dele na Steam.
- **DM:** em servidores da comunidade (PRACC), com mapa e vagas ao vivo, num servidor que você salvou, ou contra bots no seu PC.
- **Retake:** servidores da Fire Games, também ao vivo. A maioria pede conta Prime.
- **Granadas:** biblioteca com execs, smokes, flashes, molotovs e HE em 10 mapas. Você vê no radar onde cada uma cai e de onde se joga, e o CS2 abre no lugar, com a mira marcada.

Para isso, o app grava as regras do treino na pasta `cfg` do CS2 e tira ao fechar. Se você já tem regras suas lá, elas voltam como estavam.

### Quando quiser mexer mais

- **Jogar, Mudar imagem ou servidor:** gráficos, modo de tela (tela cheia ou 4:3 esticada) e vibrance, só enquanto joga. Também abre o CS2 direto num servidor.
- **Medir FPS, Comparar:** o PC sem nada contra o que está ligado agora. Em **Avançado** há a **Comparação precisa** e o teste **Tela e Windows**, com o modo de tela e ajustes que outros otimizadores usam.
- **Otimizações, Avançado:** liga e desliga cada uma na mão, limpa shaders e cria um ponto de restauração.
- **Otimizações, Avançado, Fixas no Windows:** ajustes que ficam ligados até você desfazer. Alguns pedem reinício. O app pode medir antes e depois, para você saber se valeu.

Se o PC desligar no meio, a próxima abertura desfaz o que ficou. **Desfazer tudo** faz o mesmo na mão. Os ajustes em **Fixas no Windows** têm o próprio botão **Desfazer**: use antes de apagar o app.

## O que ele não faz

- Não grava na BIOS, não instala driver e não desliga Defender, Windows Update nem VBS.
- A única proteção que dá para desligar é a integridade da memória, em **Fixas no Windows**. Vem sempre desmarcada e com aviso: ela protege contra vírus que atacam o núcleo do Windows, e a FACEIT pode exigir que esteja ligada.
- Não injeta nada no CS2 nem lê a memória dele. Fora do modo FACEIT, define em quais núcleos o jogo roda. No modo FACEIT, não toca no processo do jogo.
- Não envia dados seus nem do PC, e não recebe comandos da internet.
- Só usa a internet em **Treinar, DM e Retake**: pergunta à Steam quais servidores existem e a cada um qual mapa e quantos jogam, como faz a lista de servidores da Steam. Só com essa tela na frente. Quem recebe a pergunta vê o seu IP, como em qualquer conexão.
- Os servidores são de outras pessoas. O RAGE CLIENT não tem ligação com eles.

## Como a medição decide

Cada otimização roda entre duas corridas sem nada e é comparada com a média delas. A margem sai da variação dessas corridas sem nada entre si (95%), e nunca é menor que 1,5% no FPS médio e 3% no 1% pior. Dentro da margem, o resultado é "Sem diferença".

**Usar o melhor** deixa ligado só o que deu "Ajuda". O que não foi testado continua como está. A 4:3 esticada nunca entra sozinha, porque muda a imagem: o app conta se ajudou, e quem escolhe é você. A regra está em `Engine.Best`, em `src/Core.cs`.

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

[GPL-3.0](LICENSE). Fontes Big Shoulders Display e Archivo, licença OFL em `assets/fonts`. As granadas de `src/nades.json` vêm de [CS2-Annotations](https://github.com/ReneRebsdorf/CS2-annotations), de Rene Rebsdorf e colaboradores, licença MIT em `docs/LICENCA-GRANADAS.txt`.
O que foi descoberto no CS Client: [docs/ENGENHARIA-REVERSA.md](docs/ENGENHARIA-REVERSA.md)
