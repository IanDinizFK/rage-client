# Spec: página Treinar

Aprovada em 30/12/2026. As rotinas e a tabela de decisões foram atualizadas depois da aprovação. Mapas, rotinas, DM, granadas e o leitor de mira estão programados. O resto ainda não.

## Objetivo

Hoje o RAGE CLIENT deixa o CS2 mais leve. A página **Treinar** ajuda o jogador a jogar melhor com ele:

1. **Mapas:** abrir um mapa de treino com um clique.
2. **Mira e config:** testar a mira, a sensibilidade e a posição da arma de um profissional, e voltar atrás sem perder a sua.

**Pronto quando:** quem nunca usou o console consegue treinar mira num mapa e experimentar a config de um pro, e a config antiga volta inteira.

### Fora desta spec

- Prometer que o jogador vai melhorar. O app não mede isso.
- Baixar listas da internet, com uma exceção pedida pelo dono em 31/12/2026: os servidores de DM e Retake (abaixo). Mapas e rotinas continuam dentro do `.exe`.
- Undervolt, macros, scripts de pulo ou de spray, e qualquer coisa que toque no processo do jogo.
- Contas, ranking e conteúdo dos servidores do MIXRAGE.

## Onde fica

Item novo no topo, depois de Jogar: **Jogar, Treinar, Otimizações, Medir FPS, Raio-X do PC**.
Três abas: **Mira e prefire**, **DM** e **Granadas**. Depois entra **Mira e config**.

Seguem as regras de `DESIGN.md`: uma ação laranja por tela, no canto de baixo à direita, e o texto ao lado diz o que o clique faz.

## Parte 1: Mapas

### O que o jogador vê

Mapas agrupados pelo que treinam. Cada linha tem nome, autor, para que serve, tamanho e estado. Ele escolhe um, e o botão laranja muda:

| Estado | Botão | O que faz |
|---|---|---|
| Não baixado | Baixar na Steam | Abre a página do mapa na Steam. O jogador clica em Inscrever-se |
| Baixado | Treinar | Abre o CS2 direto no mapa, com as otimizações ligadas |
| CS2 já aberto | Copiar comando | Copia o comando para o jogador colar no console. O app não mexe no jogo aberto |
| Modo FACEIT | Treinar | Abre pela Steam, avisando que é treino e não partida FACEIT |

### Lista inicial

IDs, tamanho, data e inscritos lidos na API da Steam em 30/12/2026. A descrição vem do nome e de guias: **falta abrir cada um e conferir**.

| Treina | Mapa | ID | MB | Atualizado | Inscritos |
|---|---|---|---|---|---|
| Prefire, retake e AWP | PREGAME | 3838287398 | 25 | 17/12/2026 | 157 mil |
| Mira | Aim Botz (CS2) | 3070244462 | 130 | 02/12/2026 | 14,0 mi |
| Mira e reflexo | Aim_Rush | 3105821815 | 121 | 07/10/2026 | 6,2 mi |
| Spray | Recoil Master (CS2) | 3100869952 | 141 | 06/11/2026 | 4,5 mi |
| Prefire e granadas | Yprac Hub | 3070715607 | 203 | 07/12/2026 | 1,1 mi |
| Movimento | Movement Hub | 3355497176 | 177 | 17/12/2026 | 2,6 mi |
| Vários | TRAINING.01 | 3604696412 | 582 | 28/12/2026 | 1,8 mi |
| Vários | 5e_aimhub | 3086023598 | 182 | 19/11/2026 | 6,0 mi |
| Vários | CSStats Training Map | 3070389038 | 673 | 21/04/2026 | 6,7 mi |
| Montar a mira | crashz' Crosshair Generator v4 | 3070193546 | 75 | 25/10/2026 | 7,9 mi |

**Não entram:** as versões de CS:GO que ainda aparecem na Steam (243702660, 308490450, 1325659427, 2185699891). São populares, mas antigas.
**Candidatos:** as séries Prefire Arena e Peek & Prefire, com um arquivo por mapa. A pesquisa completa está em `rage-estudo/fichas/treino-mapas.json`, com 53 mapas.

### Como funciona

- O app já faz isso na medição: confere se o mapa foi baixado (`Game.BenchReady`), grava um `.cfg`, abre o CS2 com `+exec` e apaga o arquivo depois. `BenchReady` passa a receber o ID.
- `map_workshop` e `host_workshop_map` existem no CS2 instalado. O jogo pede o ID e o nome do mapa, que está dentro do arquivo baixado (`File` em `training.json`).
- Ao fechar o CS2, tudo é desfeito como numa partida normal. O treino não entra em **Partidas**, para não estragar a média de FPS.

### Rotinas

Uma lista curta que diz o que fazer e por quanto tempo. O jogador escolhe a rotina, o app abre o primeiro mapa e mostra os passos. Para o próximo mapa, ele fecha o jogo e clica em **Próximo passo**, ou cola o comando no console.

| Rotina | Passos |
|---|---|
| Aquecer, 15 min | Aim Botz 7, Recoil Master 5, Aim_Rush 3 |
| Mira, 30 min | Aim Botz 12, Aim_Rush 8, Recoil Master 10 |
| Prefire, 30 min | PREGAME 20 e Yprac Hub 10, no mesmo mapa competitivo |
| Movimento, 15 min | Movement Hub 15 |

Os tempos são uma proposta nossa, sem estudo por trás, e o jogador pode mudar. O app não diz que a rotina melhora a mira.

**De onde veio a ideia:** o TogsBoost não tem treino no app. Ele vende dois cursos no site, um de mira e um de mapas, e os termos proíbem copiar as aulas. Os temas são conhecimento comum de CS, então o texto e as rotinas daqui são nossos.

### DM e granadas (feitos)

- **DM contra bots:** 7 mapas oficiais, 4 dificuldades, só headshot se quiser. Todos contra todos, 9 bots, 30 minutos.
- **DM e Retake em servidores:** `Networks`, no `training.json`, tem as redes (PRACC e Fire Games) e os endereços conferidos. O jogador também pode salvar os dele. A senha nunca é guardada.
- **Como a lista se atualiza (`Servers.cs`):** cada servidor responde mapa, gente e vagas (A2S_INFO). A cada 15 s os números mudam. A cada 12 h, ou em Atualizar, o app pergunta à Steam (`GetServersAtAddress`, sem chave) quais servidores de CS2 existem nos mesmos IPs e fica com os que têm o nome da rede. Se a rede mudar para um IP novo, é preciso pôr um endereço dele em `Known`.
- **Não usamos o site da Fire Games:** a API de lá não é pública, e os servidores já respondem sozinhos.
- **Teste em 31/12/2026:** 24 de 24 responderam em 0,3 s. A busca levou 12 s e achou mais um.
- **Granadas:** mapa vazio, munição e dinheiro de sobra, com a prévia da queda. Usa `sv_cheats 1`, que só vale no servidor deste PC.
- **Biblioteca de granadas:** `nades.json` tem 424 da comunidade (MIT, com nomes nossos em português). Mais 53 guias da Valve e os radares são lidos do CS2 instalado. Nada vem do CSNADES, que não publica permissão de uso. Os 22 execs e a marca "roubada" são escolha nossa e faltam ser revisados por quem joga.
- **Como entra no jogo:** o app grava um guia em `annotations/local/<mapa>/rage_treino.txt`, no formato do próprio CS2, e um `.cfg` com `exec_async` que o carrega e leva o jogador ao lugar. Apaga os dois ao fechar.
- **Como as regras entram:** o CS2 lê `gamemode_deathmatch_server.cfg` ou `gamemode_competitive_server.cfg` depois das regras do modo. O app grava ali, soma ao que o jogador já tiver e devolve ao fechar.

### Teste no jogo, 30/12/2026

- Abriram direto, em 17 a 20 s: Yprac Hub, Aim Botz, Aim_Rush, Recoil Master, Movement Hub, 5e_aimhub e Crosshair Generator.
- O ID sozinho **não abre**: o jogo precisa do nome do mapa. O app usa o nome conferido e, se não souber, procura no arquivo baixado.
- O jogo leu os arquivos de regras do DM e das granadas, sem erro no log.
- Faltam PREGAME, TRAINING.01 e CSStats, que não estavam baixados.

## Parte 2: Mira e config

### O que o jogador vê

- **Lista de pros** com busca. Cada um mostra a mira desenhada, eDPI, resolução e **a data em que foi conferido**.
- **Colar um código** de mira `CS...` (46 letras) de um amigo ou streamer. Funciona sem depender da lista. Código antigo `CSGO-...` ganha um aviso de que o jogo mudou o formato.
- **Antes e depois:** a mira do jogador ao lado da escolhida, com o que vai mudar.
- Caixas para escolher as partes: **Mira**, **Sensibilidade**, **Posição da arma**. Só Mira vem marcada.

### Dois jeitos de usar

| Botão | O que acontece |
|---|---|
| **Experimentar** (laranja) | Abre no Aim Botz com a config nova. Ao fechar o jogo, a sua volta |
| Ficar com ela | A config nova fica. A antiga vai para **Minhas configs** |

**Minhas configs** guarda as últimas 10, e a primeira de todas nunca é apagada. **Voltar para a minha** aparece sempre que houver algo diferente do original.

### Regras

- **Sensibilidade é convertida pelo DPI.** Copiar o número só serve para quem usa o mesmo DPI. O app pergunta o DPI do jogador e calcula: `eDPI do pro ÷ DPI do jogador`.
- **Resolução não é copiada.** O app mostra a do pro e aponta para 4:3 esticada, em Jogar.
- **Opções de inicialização dos pros não são copiadas.** Há `-noreflex`, `-high` e portas de rede na lista, que podem piorar o jogo dos outros.
- **O `autoexec.cfg` do jogador nunca é alterado.** Se ele definir a mesma opção, o app avisa que o autoexec pode mandar mais.
- **Só comandos conhecidos, com número dentro do limite.** Nada do arquivo de pros nem do código colado vai direto para o `.cfg`. É a mesma ideia de `Game.Connect`.

Comandos permitidos, todos encontrados no CS2 instalado:

- **Mira:** os 24 que `Crosshair.Commands()` gera, em `src/Crosshair.cs`.
- **Mouse:** `sensitivity`, `zoom_sensitivity_ratio`
- **Arma:** `viewmodel_fov`, `viewmodel_offset_x`, `viewmodel_offset_y`, `viewmodel_offset_z`, `viewmodel_presetpos`

**O sistema de mira mudou em 22/09/2026** (notas da Valve). As medidas agora são em pixels, com a altura da tela de referência, e o código virou `CS` e 44 letras. `cl_crosshairsize`, `cl_crosshairgap` e `cl_crosshairthickness` ainda aparecem no jogo, mas são do sistema antigo e não entram.

### Desfazer

O CS2 grava essas opções na conta, em `cs2_user_convars_0_slot0.vcfg`. A medição já guarda e devolve esse arquivo inteiro. Aqui não serve: devolver tudo apagaria o que o jogador mudou durante o treino.

- Guardar o valor antigo **de cada opção** antes de abrir o jogo.
- Ao fechar, devolver só as que ainda estão com o valor do pro. Se o jogador mexeu numa delas, a escolha dele fica.
- Se o PC desligar no meio, a próxima abertura desfaz, como já acontece hoje.
- **Testar:** se a nuvem da Steam traz de volta o valor do pro depois do desfazer.

### De onde vêm os dados dos pros

A lista de 30 pros do CSBoost **não serve**: usa o formato antigo de mira, tem 7 miras inconsistentes, e a fonte dela não permite reprodução em massa.

A nossa tem 10, conferidos em 30/12/2026: FalleN, KSCERATO, yuurih, molodoy, biguzera, donk, ZywOo, m0NESY, ropz e sh1ro. O NiKo saiu porque as fontes discordam da sensibilidade. Os dados e as fontes estão em `rage-estudo/fichas/treino-pros.json`.

- Os 10 códigos passam na verificação e batem com os valores publicados.
- FalleN, KSCERATO, molodoy e ropz têm uma segunda fonte fraca para a sensibilidade. A do biguzera está em dúvida: 1.75 ou 1.85.
- Cada pro mostra link e data. Depois de 90 dias, a data ganha o aviso "pode ter mudado". Sem foto, sem logo de time e sem dar a entender que o pro apoia o app.

## Partes do código

| Arquivo | O que muda |
|---|---|
| `src/Train.cs`, `src/TrainView.cs` (feitos) | Mapas, rotinas e a página |
| `src/Crosshair.cs` (feito) | Leitor do código de mira, comandos permitidos e conversão de sensibilidade |
| `src/training.json` (novo) | Mapas e pros. Vai dentro do `.exe` |
| `src/Core.cs` | `BenchReady` por ID, abrir mapa de treino, novo tipo de desfazer por opção |
| `src/Main.xaml`, `Views.cs`, `App.cs`, `Preview.cs` | Página, abas, estados e imagens de conferência |
| `tests/TrainTests.cs`, `tests/CrosshairTests.cs` (feitos) | Testes abaixo |
| `build.ps1` | Incluir o `training.json` |
| `README.md`, `DADOS-EXPORTADOS.md` | Explicar a página. O arquivo exportado **não** leva mira, sensibilidade nem mapas |

## Testes

**Automáticos**
- Código de mira: válido, inválido, soma de verificação errada, texto qualquer e tentativa de esconder comando (`; quit`).
- Todo pro da lista: código válido, igual aos comandos, com duas fontes e data.
- Todo comando gerado está na lista permitida e dentro do limite.
- Sensibilidade: eDPI 800 com DPI 1600 dá 0,5.
- Desfazer: opção intacta volta, opção que o jogador mudou fica.

**No jogo, antes de publicar**
- Os dez mapas abrem pelo app.
- Experimentar, fechar e conferir que a config voltou. Repetir desligando o app no meio.
- Repetir com a nuvem da Steam ligada e desligada.

## Ordem de entrega

1. **Testes no jogo** que podem mudar o plano: abrir mapa só com o ID, e o desfazer com a nuvem da Steam.
2. **v0.6.0:** mapas, rotinas, DM, granadas e o app mais simples.
3. **v0.7.0:** colar código de mira, Experimentar, Ficar com ela e Minhas configs.
4. **v0.8.0:** lista de pros e sensibilidade convertida.
5. **Depois:** guia próprio por mapa e por lado (TR e CT).

Os mapas vêm primeiro porque são simples e úteis sozinhos. Os pros vêm por último porque dependem de conferir dados à mão.

**Publicação:** nenhuma versão nova sai antes da resposta da Microsoft sobre a v0.5.0. Um `.exe` novo pode ser acusado de novo.

## Riscos

| Risco | O que fazer |
|---|---|
| O autor tira o mapa da Steam | O botão abre a página, e o jogador vê. Conferir os IDs a cada versão |
| Atualização do CS2 muda um comando | O teste dos comandos contra o jogo instalado roda antes de cada versão |
| O jogador perde a config dele | A primeira config nunca é apagada, e o valor antigo é guardado antes de mudar |
| Dado de pro errado | Duas fontes, data à vista e teste automático do código |

## Para o dono do projeto decidir

| # | Pergunta | Sugestão | Decisão |
|---|---|---|---|
| 1 | Nome da página | Treinar | Sim |
| 2 | Mapas primeiro, pros por último? | Sim | Sim |
| 3 | Quantos pros, e quais? | 10, metade brasileiros | Quantidade aprovada. Falta a lista de nomes |
| 4 | Treino com as otimizações ligadas? | Sim, para treinar com o mesmo FPS da partida | Sim |
| 5 | Incluir TRAINING.01 (582 MB)? | Entrou na lista, falta testar | |
