# Como o CS Client melhorava o FPS

Análise estática do CSClient 0.1.276 (`core.asar`) e do serviço 0.1.9 (`csclient-service.exe`), com REA 7.2.0 e Ghidra 12.2.

## Arquitetura

- **Interface (Electron, `core.asar`)**: escolhe o preset e pede as receitas ao servidor.
- **Serviço `csclient-service` (Rust, SYSTEM)**: energia, afinidade, NVIDIA, registo e serviços.
- **Helper**: resoluções, vibrance e escala da GPU.

Ao ativar, o cliente chamava `booster.getOperationSets({ preset, hardware, capabilities })` e recebia listas de operações.
Cada operação guardava o valor antigo antes de aplicar. As de tipo `session` eram revertidas ao fechar o jogo; as `persistent` ficavam.

**As receitas vinham do servidor e não há cópia neste PC.** O que se segue é o que está dentro do próprio cliente.

## Confirmado no código

| O quê | Detalhe | Onde |
| --- | --- | --- |
| Presets | `competitive`, `performance`, `balanced`, `keep-settings` | `preset-select`, `getPreset` |
| Plano de energia | "CSClient Performance", 29 definições + 2 conforme a marca do CPU | serviço, `0x1405c4af0`, usado em `0x140030a85` |
| Threads | `-threads` = núcleos disponíveis para o jogo + 1 | `CF`, `xF`, `eI` |
| Apps em segundo plano | movidas com CPU Sets para os processadores que o CS2 não usa | serviço, `background_apps` |
| Windows | `GpuPreference=2` e `HIGHDPIAWARE` para o `cs2.exe` | `ER`, `aR` |
| Shaders | limpeza das caches do CS2, NVIDIA, AMD e Intel | `clearShaderCache` |
| Undervolt AMD | Curve Optimizer: Zen2 -5, Zen3 -10, Zen4 -15, Zen5 -20, com o driver PawnIO | `Ka`, `AmdCoService` |
| Undervolt GPU | teste automático e aplicação só com o jogo aberto | `gpu-undervolt` |
| Integridade de memória | operação persistente `memory-integrity` (desliga o HVCI) | `hB` |

| Benchmark | mapa da Workshop `3240880604`, `-novid -condebug +fps_max 0 +exec benchmark`; lê `[VProf] FPS: Avg, P1` no console | `runSingleBenchmarkTest` |
| Opções do jogador | lidas da Steam e somadas às do boost no `-applaunch` | `getBaseLaunchOptions` |

## Ainda por trazer

Pro Config, código de mira e undervolt automático.

## Inferido

- **Perfil NVIDIA**: o bundle contém uma lista de 38 definições com valores, mas o código local não a envia ao driver. É quase certo ser o modelo usado pelo servidor.
- **Afinidade do CS2**: a máscara vinha do servidor. Uso a que corresponde ao cálculo de `-threads`, que assume o mesmo conjunto de processadores.
- **Resolução**: `competitive` e `performance` parecem ter baixado a resolução (há limites só para esses dois e uma referência a 1280x960). Não é aplicado.

## Desconhecido

- Valores de vídeo de cada preset, linhas de config, processos fechados e serviços parados. No RAGE CLIENT os presets de vídeo e a lista de serviços são escolhas próprias.

## Deixado de fora de propósito

- **Undervolt de CPU e GPU**: exige um driver de kernel e pode bloquear o PC.
- **Desligar a integridade de memória**: reduz a segurança do Windows.

## Diferenças em relação ao original

- O plano de energia nunca suspende o PC (o original suspendia aos 30 minutos).
- Ao repor o vídeo, só voltam atrás as opções que a ferramenta mudou e que não foram alteradas dentro do jogo.

## Primeira medição (2026-12-29)

Ryzen 7 5800XT, RTX 5060 Ti, vídeo do jogador, uma corrida de cada, sem boost primeiro.

| | Sem boost | Com boost | Diferença |
| --- | --- | --- | --- |
| FPS médio | 476,3 | 520,9 | +9,4% |
| 1% pior | 158,0 | 174,8 | +10,6% |

Falta repetir em ordem trocada: a segunda corrida pode ganhar com o cache já quente. O PC já usava o plano Desempenho Máximo.

## Partida no FACEIT, 29/12/2026 (gravação, 17:00 a 17:46)

236 leituras com o jogo rodando, uma a cada 10 s, Ryzen 7 5800XT + RTX 5060 Ti. A gravação parou quando a sessão fechou.

- Processador lógico 0: 68% de média, o mais carregado, e 85% ou mais em 23 leituras. Os do fim (12 a 15): 38, 32, 20 e 15%.
- Placa de vídeo: 79% de média, 95% ou mais em 31 leituras (13%). Na maior parte do tempo não é ela que limita.
- Outros programas que dá para mover: Discord 14%, Steam (janelas) 7%, Chrome 7% de um processador lógico.

**Mudança que saiu daí:** sem afinidade no jogo (FACEIT, ou a opção desligada), os outros programas iam para a lista do CS Client, que inclui o 0. Agora vão para os E-cores ou para os últimos núcleos (`Cpu.Quiet`). O ganho em FPS ainda não foi medido.

## Versão 0.2 (30/12/2026)

Saiu do estudo de 17 fontes (outros otimizadores e guias) e das provas conferidas.

- **Uma por uma:** mede cada otimização sozinha, com margem de erro. O CS Client media uma corrida de cada lado e limpava os shaders só antes da corrida sem boost.
- **Núcleos, dois jeitos:** fixo (afinidade) e flexível (CPU Sets). Num teste publicado com um 7800X3D, no mesmo mapa, deram +8,7% e +8,4% (github.com/9Erza/CS2-Optimization-Guide).
- **Ryzen X3D de dois blocos:** o bloco com mais cache é achado pelo tamanho do L3, e não pelo nome. Nesses, o plano de energia do Windows fica como está.
- **Raio-X:** só leitura. Inclui o que a FACEIT exige (artigo 23117181142556 do suporte).
- **Conferência:** o plano de energia, o perfil NVIDIA e o registro são lidos de volta depois de aplicados.
- **V-Sync:** quem joga com V-Sync não tem mais a opção desligada no driver.
- **Medição:** a corrida é repetida se o CS2 perder o foco. A precisa ganhou uma corrida de aquecimento, que não conta.

### Primeira medição uma por uma (30/12/2026, 01:59 a 02:35)

Ryzen 7 5800XT, RTX 5060 Ti, 14 corridas, a primeira de aquecimento. Base: 486,5 FPS, 1% pior 171,8. Margem: 1,5% e 9,3%.

| Otimização | FPS médio | 1% pior | Resultado |
| --- | --- | --- | --- |
| Núcleos, flexível (CPU Sets) | +6,3% | +3,5% | ajuda |
| Núcleos, fixo (afinidade) | +3,6% | +0,3% | ajuda |
| `-threads` sozinho | +0,3% | +1,3% | sem diferença |
| Energia no máximo | +0,1% | +2,5% | sem diferença |
| Driver NVIDIA (36 de 38 aplicados) | -0,5% | -1,5% | sem diferença |
| Afastar outros programas | -0,8% | +1,1% | sem diferença |

Nenhuma mudança no 1% pior passou da margem. O PC já usava o Desempenho Máximo. Falta medir `-threads` junto com os núcleos: a primeira medição, com tudo ligado, tinha dado +9,4%, mas a corrida sem otimização foi a primeira, com o cache frio (aqui o aquecimento deu 478 contra 486).

Segunda medição dos núcleos (30/12/2026, 11:29). Base: 492,2 FPS, 1% pior 174,9. Margem: 1,5% e 7,6%.

| Jeito | FPS médio | 1% pior | Resultado |
|---|---|---|---|
| Fixo | +5,0% | +3,0% | ajuda |
| Flexível (CPU Sets) | +5,2% | +8,6% | ajuda |
| Fixo, com `-threads` | +5,4% | +11,0% | ajuda |
| Flexível, com `-threads` | +5,3% | +8,4% | ajuda |

Os quatro empatam dentro da margem, então o app escolhe o mais leve: flexível, sem `-threads`.

Tela e Windows (30/12/2026, 11:00). Base: 491,5 FPS, 1% pior 174,8, em janela, 1920 x 1080. Margem: 3,9% e 8,8%.

| Ajuste | FPS médio | 1% pior | Resultado |
|---|---|---|---|
| 4:3 esticada, 1280 x 960 | +10,9% | +0,5% | ajuda |
| Tela cheia | -1,7% | -3,0% | sem diferença |
| Tela cheia, sem as otimizações do Windows | 0,0% | -4,6% | sem diferença |
| Outros programas com menos prioridade | -0,2% | +3,5% | sem diferença |
| Pausar serviços | -0,3% | +1,2% | sem diferença |

Uma corrida por ajuste. O atraso do mouse (input lag) não foi medido.

## Versão 0.5 (30/12/2026)

- **Visual novo:** quatro páginas no topo, abertura animada e regras em `docs/DESIGN.md`. Nada anima com o CS2 aberto ou a janela minimizada.
- **Exportar dados do teste:** um arquivo para o jogador ler, salvar e mandar se quiser. O app não envia nada. Ver `docs/DADOS-EXPORTADOS.md`.

## Versão 0.4 (30/12/2026)

- **Página Windows:** ajustes que ficam ligados até o jogador desfazer, com diário próprio em `HKLM\SOFTWARE\RageClient`, valor `Package`. O valor antigo é gravado antes da mudança. Se outro programa mudar o valor depois, o desfazer não pisa nele.
- **Antes e depois:** aquecimento e 3 corridas de cada lado do reinício. A margem (95%) sai da variação dentro de cada lado.
- **Reinício:** o app confere se o Windows iniciou de novo. Desligar com a inicialização rápida não conta.
- **Entraram:** HAGS, Modo de Jogo, otimização de jogos em janela, compressão de memória e envio de atualizações a outros PCs. Nenhum mexe em segurança.
- **Integridade da memória (HVCI):** opção desmarcada por padrão, com aviso, incluída por decisão do dono do projeto. Só desliga a HVCI, a VBS continua. Não aparece se a empresa ou o firmware travou a opção.
- **Widgets:** ficou de fora. O Windows 11 26300 recusou a política `AllowNewsAndInterests` mesmo como administrador, e o app não contorna isso.
- **Raio-X:** conta os programas que abrem com o Windows.

## Versão 0.3 (30/12/2026)

- **Tela e Windows:** segunda bateria, com tela cheia, otimizações de tela cheia, 4:3 esticada, prioridade dos outros programas, Game Bar e serviços. Só testa o que ainda não está assim no PC.
- **Partidas:** FPS, 1% pior e engasgos da partida real, por ETW. A regra do engasgo segue a do CS Client, com o Hz do monitor como referência em vez de 60 FPS fixos.
- **Imagem:** tela cheia, 1280 x 960 esticada e vibrance (NVAPI), tudo desfeito ao fechar.
- **Servidor:** abre o CS2 já entrando num endereço. A senha não é guardada.
- **Raio-X:** Resizable BAR e modo de tela. **Ponto de restauração** do Windows na página Otimizações.

### Ajustes famosos que ficaram de fora, e por quê

| Ajuste | Quem usa | O que foi conferido |
| --- | --- | --- |
| `Win32PrioritySeparation` 38 | optimizerDuck, AtlasOS, ReviOS | igual ao padrão do Windows de mesa (2): mesma fatia de 17 ms medida, e os mesmos campos na documentação |
| `Win32PrioritySeparation` 36 | TogsBoost | mesma fatia, mas tira a vantagem do programa em primeiro plano, que é o jogo |
| Timer global do Windows | CSBoost, TogsBoost, PC-Tuning, AtlasOS | o `tier0.dll` do CS2 já chama `ZwSetTimerResolution` e `timeBeginPeriod` por conta própria |
| MMCSS (`SystemResponsiveness`) | CSBoost, optimizerDuck, TogsBoost, AtlasOS | nas DLLs do CS2, só a `SDL3.dll` cita a função do MMCSS; o motor do jogo não |
| `PowerThrottlingOff` | optimizerDuck | tira a economia dos programas de fundo, o contrário do que interessa |
| Aceleração do mouse | 7 ferramentas | não é FPS, e o CS2 lê o mouse direto |

A busca nas DLLs é por texto: mostra que a função é citada, não quando ela roda.
