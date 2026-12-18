# Feature Specification: Administração de contas pela interface, tema claro/escuro, layout responsivo e base compartilhada (L5)

**Feature Branch**: `feat/l5-administracao` (uma branch por bloco a partir dela, conforme tasks.md)

**Created**: 2026-12-12

**Status**: Planejada (spec, plano e tarefas prontos; implementação a partir da Phase 36)

**Input**: User description: "L5 — Administração de contas pela interface, tema claro/escuro,
layout responsivo e base compartilhada. P1 administração de contas pela interface (US8), P2 tema
claro e escuro (US9), P3 layout responsivo com páginas como casca (US10), P4 base compartilhada
entre módulos (decisão, US11), mais os itens já programados: tipos do contrato gerados do OpenAPI,
guia de consultas, tabela de decisão de estado, formulários e validação de resposta, componente
composto e E2E com falhas simuladas. Fora do escopo: recuperação de senha por e-mail, cadastro
aberto, login social/SSO, MFA, conta compartilhada entre empresas." (texto completo no pedido
de 2026-12-12)

**Governance**: [Constituição do projeto](../../.specify/memory/constitution.md).

**Base**: a fundação descrita em [001-fullstack-foundation](../001-fullstack-foundation/spec.md),
entregue na `main` da L1 à L4 (US1–US7). Esta especificação continua a numeração da 001:
histórias US8–US11, requisitos FR-035 em diante, NFR-014 em diante e critérios SC-010 em
diante. Referências como "FR-033" sem prefixo apontam para a 001. As regras da 001 continuam
valendo, exceto onde esta especificação as revisa de forma explícita (FR-033 e ADR 0002).

## Clarifications

### Session 2026-12-12

- Q: Como o perfil de acesso se relaciona com as concessões individuais de permissão que a CLI faz hoje? → A: As permissões da conta passam a ser só as do perfil. Concessões individuais deixam de existir; a CLI troca `permissao conceder/revogar` por um comando de troca de perfil, e a migração atribui um perfil às contas existentes (FR-038, FR-059, FR-060).
- Q: A senha que o administrador define ao criar ou redefinir uma conta vale para sempre ou é provisória? → A: Provisória, com troca obrigatória no primeiro acesso e depois de cada redefinição; a tela "Trocar minha senha" fica disponível a qualquer momento (FR-042, FR-057, FR-058).
- Q: Como nasce o primeiro administrador de cada empresa, e como o mantenedor mantém acesso de suporte a várias empresas? → A: Na preparação de cada empresa, a CLI cria o administrador do cliente e uma conta de suporte individual do mantenedor, ambas Administrador com senha provisória trocada no primeiro login. Superusuário entre empresas e conta padrão criada por migration foram descartados: o primeiro exigiria cadastro central (ADR 0001, Constituição IV), o segundo poria credencial no código ou na imagem (ADR 0002) (FR-050).

### Session 2026-12-13

- Q: Como fica a correção de nome e e-mail de uma conta já criada? → A: Meio-termo. Enquanto a senha provisória da criação está pendente (a pessoa nunca entrou), o administrador corrige nome e e-mail; depois do primeiro acesso, só a própria pessoa corrige o próprio nome e o e-mail fica fixo. Cada correção gera registro no histórico (FR-044, FR-058).
- Q: A senha provisória deve ter prazo de validade? → A: Sim, 7 dias contados da criação ou da redefinição; vencida, para de funcionar e o administrador redefine (FR-057).
- Q: Ao reativar uma conta desativada, a senha antiga volta a valer? → A: Não; reativar exige, na mesma ação, uma senha provisória nova definida pelo administrador (FR-046, FR-060).
- Q: Ao bloquear ou desativar uma conta, o administrador informa um motivo? → A: Sim, escolha obrigatória numa lista fixa em código (desligamento, afastamento, suspeita de uso indevido, outro), gravada no histórico; sem texto livre (FR-044, FR-051).

### Session 2026-12-14

- Q: O administrador do cliente pode redefinir a senha ou corrigir os dados da conta de suporte do mantenedor? → A: Não. A conta de suporte é protegida: o cliente pode bloquear, desbloquear e desativar, mas não redefinir senha, corrigir dados, trocar perfil, encerrar sessões nem reativar; isso só pelo procedimento restrito. Ela aparece marcada como suporte na lista (FR-044, FR-050).
- Q: A lista de contas mostra a data do último acesso? → A: Sim; mostra a data da última entrada bem-sucedida (ou "nunca entrou"), permite ordenar por ela e filtrar contas sem acesso há mais de 30 ou 90 dias; só a data, sem IP nem dispositivo (FR-043).
- Q: Os perfis ficam só Administrador e Usuário? Será possível criar e personalizar perfis depois? → A: Na L5, os dois perfis são fixos em código e o produto derivado acrescenta perfis em código; a personalização por empresa pela tela fica para etapa futura, mas o desenho da L5 DEVE permiti-la sem migrar contas nem mudar a regra "conta tem um perfil" (FR-035).

## User Scenarios & Testing *(mandatory)*

### User Story 8 - Administrar as contas da empresa pela interface (Priority: P1)

Hoje toda conta nasce e muda pelo procedimento restrito de operação (CLI), o que exige acesso
ao servidor para tarefas do dia a dia, como incluir alguém novo ou tirar o acesso de quem
saiu. Um administrador da empresa passa a fazer isso pela própria aplicação: cria contas com
nome de exibição, e-mail de login, perfil de acesso e senha inicial; lista e busca as contas;
troca o perfil; bloqueia e desbloqueia; desativa e reativa; redefine a senha; encerra as
sessões. Cada conta pertence só àquela empresa e recebe suas permissões pelo perfil. A senha
definida pelo administrador é provisória: a pessoa a troca no primeiro acesso, e qualquer
conta pode trocar a própria senha quando quiser. O primeiro administrador do cliente e a
conta de suporte do mantenedor continuam nascendo pelo procedimento restrito, e a empresa
nunca fica sem um administrador ativo.

**Why this priority**: é a capacidade que tira a operação rotineira de acesso do servidor e
a primeira funcionalidade de produto sobre a fundação. Sem ela, todo produto derivado depende
de um operador técnico para cada mudança de conta.

**Independent Test**: com um administrador criado pela CLI, entrar pela interface, criar uma
conta com perfil comum, entrar com ela em outra aba anônima e trocar a senha provisória,
voltar ao administrador e
bloquear, desbloquear, trocar o perfil, redefinir a senha, encerrar as sessões, desativar e
reativar a conta, conferindo o efeito de cada ação na conta-alvo e um registro de auditoria
por ação, com o administrador como autor.

**Acceptance Scenarios**:

1. **Given** um administrador autenticado, **When** ele cria uma conta com nome, e-mail,
   perfil "Usuário" e senha inicial que atende à política, **Then** a conta aparece na lista
   como ativa, com o perfil escolhido e senha provisória pendente, e a pessoa consegue
   entrar com esse e-mail e senha.
2. **Given** uma conta com o e-mail `pessoa@exemplo.test` já existente na empresa, inclusive
   desativada, **When** o administrador tenta criar outra com o mesmo e-mail, em qualquer
   combinação de maiúsculas e minúsculas, **Then** a criação é recusada com erro de conflito
   no campo e-mail e nenhuma conta é criada.
3. **Given** duas empresas instaladas, cada uma com seu banco, **When** o mesmo e-mail é
   cadastrado nas duas, **Then** as duas criações têm sucesso e cada conta só entra na
   própria empresa.
4. **Given** a lista de contas, **When** o administrador busca por parte do nome ou do e-mail,
   filtra pela situação (ativa, bloqueada, desativada) e muda de página, **Then** a lista
   mostra só as contas correspondentes, e a busca, o filtro e a página ficam no endereço da
   tela (voltar e recarregar mantêm a mesma visão).
5. **Given** uma conta com sessão aberta, **When** o administrador a bloqueia, desativa,
   troca seu perfil ou redefine sua senha, **Then** todas as sessões dessa conta são
   encerradas e a próxima operação dela exige nova entrada (ou é recusada, se a conta não
   puder mais entrar).
6. **Given** uma conta bloqueada ou desativada, **When** o administrador a desbloqueia ou
   reativa, **Then** a conta volta a poder entrar (na reativação, só com a senha provisória nova
   definida na mesma ação; a antiga não funciona), e as sessões encerradas antes continuam
   encerradas.
7. **Given** um único administrador ativo na empresa, **When** qualquer ação deixaria a
   empresa sem administrador ativo (rebaixar, bloquear ou desativar o último, inclusive por
   duas ações simultâneas de administradores diferentes), **Then** a ação é recusada com erro
   de conflito e nada muda.
8. **Given** um administrador autenticado, **When** ele tenta trocar o próprio perfil,
   bloquear-se, desativar-se, redefinir a própria senha pela administração ou encerrar as
   próprias sessões pela administração, **Then** a ação é recusada como violação de regra,
   e a interface não oferece essas ações na própria conta.
9. **Given** uma conta autenticada sem permissão de ler contas, **When** ela chama qualquer
   rota de contas, mesmo com o identificador de uma conta existente, **Then** recebe acesso
   negado sem nenhum dado de conta, e o item "Contas" não aparece na navegação.
10. **Given** uma conta com permissão de ler contas mas sem a de gerenciar, **When** ela tenta
    qualquer alteração, **Then** recebe acesso negado e a interface mostra a lista sem as
    ações de alteração.
11. **Given** qualquer ação de alteração bem-sucedida, **When** o histórico de operações é
    consultado pelo procedimento restrito, **Then** existe exatamente um registro da ação,
    com o tipo, a conta-alvo, o administrador autenticado como autor e a correlação, sem
    senha nem dado de sessão.
12. **Given** uma mutação enviada sem o token antifalsificação válido, **When** o servidor a
    recebe, **Then** ela é recusada antes de qualquer efeito.
13. **Given** uma conta com senha provisória, **When** a pessoa entra, **Then** a interface
    mostra só a tela de troca de senha (e o "Sair"); qualquer outra operação é recusada no
    servidor até a troca; depois de trocar, ela segue para "Meu acesso" sem entrar de novo.
14. **Given** uma conta autenticada, **When** ela troca a própria senha pela barra do usuário
    informando a senha atual correta e uma nova válida, **Then** as outras sessões dela são
    encerradas, a sessão atual continua, e o histórico ganha um registro com ela como autora.
15. **Given** a troca da própria senha, **When** a senha atual está errada ou a nova é igual
    à atual ou fora da política, **Then** a troca é recusada sem efeito, e a senha atual
    errada conta como tentativa inválida para o bloqueio temporário.
16. **Given** uma empresa recém-preparada pelo procedimento restrito, **When** o guia de
    preparação é seguido, **Then** existem exatamente duas contas Administrador (cliente e
    suporte), ambas com senha provisória, e nenhuma conta ou senha padrão veio de migration
    ou imagem.
17. **Given** uma empresa com contas criadas antes desta etapa, **When** a migração é
    aplicada, **Then** toda conta tem o perfil Usuário, nenhuma vira Administrador pela
    migração, as concessões individuais deixam de existir, e o procedimento restrito promove a
    Administrador a conta escolhida.
18. **Given** uma conta criada com e-mail digitado errado e que nunca entrou, **When** o
    administrador corrige o e-mail e o nome, **Then** a pessoa entra com o e-mail certo e a
    senha provisória, e o histórico guarda os valores anterior e novo; **Given** uma conta
    que já trocou a senha provisória, **When** o administrador tenta corrigir nome ou e-mail,
    **Then** a correção é recusada e nada muda.
19. **Given** uma conta autenticada, **When** ela corrige o próprio nome em "Minha conta",
    **Then** o novo nome aparece no cabeçalho e na lista de contas, e o histórico guarda o
    valor anterior e o novo; o e-mail não aparece como editável.
20. **Given** uma senha provisória definida há mais de 7 dias e nunca trocada, **When** a
    pessoa tenta entrar com ela, **Then** a entrada é recusada com a orientação de pedir nova
    senha ao administrador; depois da redefinição, a senha nova funciona por mais 7 dias.
21. **Given** um administrador bloqueando ou desativando uma conta, **When** ele confirma sem
    escolher um motivo da lista, **Then** a ação é recusada; com o motivo escolhido, a ação
    tem sucesso, o motivo aparece no detalhe da conta e fica no registro do histórico.
22. **Given** a conta de suporte do mantenedor na lista, **When** o administrador do cliente a
    abre, **Then** ela aparece marcada como suporte, com só as ações de bloquear, desbloquear e
    desativar; redefinir senha, corrigir dados, trocar perfil, encerrar sessões ou reativar
    pela API são recusados sem efeito.
23. **Given** contas que entraram em datas diferentes e uma que nunca entrou, **When** o
    administrador ordena a lista por último acesso ou filtra por "mais de 90 dias" ou "nunca
    entrou", **Then** a lista mostra a data da última entrada de cada conta (ou "nunca
    entrou") e só as contas que atendem ao filtro.

---

### User Story 9 - Escolher tema claro ou escuro (Priority: P2)

Quem usa a aplicação por muitas horas, ou em ambientes escuros, quer escolher entre tema
claro e escuro. Na primeira vez, a interface segue a preferência do sistema operacional.
A pessoa pode trocar pela barra do usuário, ao lado do nome e do "Sair", e a escolha
acompanha a conta em qualquer dispositivo, sem guardar nada no navegador.

**Why this priority**: melhora conforto e acessibilidade em todas as telas, mas não muda
o que cada pessoa pode fazer. Depende só da casca existente.

**Independent Test**: com o sistema operacional em modo escuro, abrir a tela de entrada e
conferir o tema escuro; entrar, escolher "Claro" na barra do usuário, recarregar e entrar
de novo em outro navegador, conferindo o tema claro nos dois; rodar a verificação de
acessibilidade nos dois temas.

**Acceptance Scenarios**:

1. **Given** uma conta que nunca escolheu tema e o sistema em modo escuro, **When** a pessoa
   entra, **Then** a interface aparece no tema escuro; se o sistema mudar para claro com a
   página aberta, a interface acompanha sem recarregar.
2. **Given** uma pessoa autenticada, **When** ela escolhe "Escuro", "Claro" ou "Sistema" na
   barra do usuário, **Then** o tema muda na hora, a escolha fica salva na conta e vale nas
   próximas entradas, em qualquer dispositivo.
3. **Given** uma conta com tema "Claro" salvo e o sistema em modo escuro, **When** a página é
   recarregada, **Then** nenhum conteúdo autenticado aparece no tema escuro antes de passar
   para o claro.
4. **Given** a gravação da escolha falha (servidor indisponível), **When** a pessoa troca o
   tema, **Then** a interface volta ao tema anterior e avisa que a escolha não foi salva.
5. **Given** qualquer tela em qualquer um dos temas, **When** a verificação automática de
   acessibilidade roda, **Then** não há violação séria ou crítica, incluindo contraste.
6. **Given** a tela de entrada ou outra tela sem sessão, **When** ela é exibida, **Then**
   segue a preferência do sistema operacional, sem alternância (não há conta onde salvar).

---

### User Story 10 - Usar a aplicação no celular e no computador (Priority: P3)

A aplicação precisa funcionar bem do celular ao monitor largo. Cada tela mostra a mesma
informação e as mesmas ações nos dois tamanhos, com a apresentação adequada: tabela no
computador, lista de cartões no celular, por exemplo. Para quem desenvolve, cada tela passa a
ser uma casca fina (busca dados e orquestra) e a apresentação fica em componentes da tela
e em um kit de componentes visuais reutilizáveis, sem regra de negócio.

**Why this priority**: a casca já é responsiva; esta história leva o mesmo cuidado às telas
e fixa o padrão antes de os módulos de negócio multiplicarem telas. Depende das telas da
US8 para ter um caso real além de "Meu acesso".

**Independent Test**: abrir "Meu acesso" e "Contas" com 320 px e 1280 px de largura,
conferindo que não há rolagem horizontal, que todas as informações e ações existem nos dois
tamanhos e que o leitor de tela anuncia cada informação uma única vez.

**Acceptance Scenarios**:

1. **Given** a tela de contas em uma janela de 320 px de largura, **When** ela é exibida,
   **Then** as contas aparecem em lista adequada à largura, sem rolagem horizontal, com as
   mesmas informações e ações da versão larga.
2. **Given** a mesma tela em 1280 px, **When** ela é exibida, **Then** as contas aparecem em
   tabela, com cabeçalhos de coluna associados às células.
3. **Given** qualquer tela, **When** a largura muda com a página aberta, **Then** a
   apresentação se adapta sem perder o que foi digitado, o filtro ou a página.
4. **Given** um leitor de tela em qualquer largura, **When** ele percorre a tela, **Then**
   cada informação e cada ação é anunciada uma única vez (a variante fora de uso não fica na
   árvore de acessibilidade).
5. **Given** zoom de 200% no navegador, **When** qualquer tela é usada, **Then** todo conteúdo
   e toda ação continuam alcançáveis.

---

### User Story 11 - Decidir o que é base compartilhada e o que é módulo (Priority: P4)

Quem deriva produtos precisa saber onde colocar código reutilizável por vários módulos sem
quebrar a regra de que módulo é capacidade de negócio com dependência por contrato. Esta
história produz uma decisão registrada: o que é "compartilhado" (biblioteca técnica, sem
regra de negócio), o que é módulo, onde cada um mora, e as regras de dependência verificadas
automaticamente.

**Why this priority**: não entrega comportamento a quem usa a aplicação, mas evita que o
primeiro módulo de negócio crie uma pasta "comum" sem regra. Pode ser feita depois das
outras histórias, usando o kit visual da US10 como primeiro exemplo concreto.

**Independent Test**: ler a decisão registrada e introduzir, de propósito, uma dependência
proibida (código compartilhado que importa um módulo, módulo que importa a parte interna de
outro) no backend e no frontend; as verificações automáticas falham nos dois casos.

**Acceptance Scenarios**:

1. **Given** a decisão registrada, **When** alguém precisa de um utilitário técnico usado por
   dois módulos, **Then** a decisão diz onde ele mora e o que pode e não pode depender dele.
2. **Given** as verificações de arquitetura, **When** código compartilhado passa a depender de
   um módulo ou de regra de negócio, **Then** a verificação falha no CI.
3. **Given** as verificações de arquitetura, **When** um módulo importa a parte interna de
   outro, **Then** a verificação falha no CI (regra já existente, mantida).

---

### Edge Cases

- **E-mail com maiúsculas, espaços ou formato inválido**: comparado sem distinção de
  maiúsculas e sem espaços nas pontas; formato inválido é recusado por campo antes de
  qualquer consulta.
- **E-mail de conta desativada**: continua reservado; a criação é recusada e o caminho é
  reativar a conta existente (o histórico fica ligado a ela).
- **Duas criações simultâneas com o mesmo e-mail**: só uma tem sucesso; a outra recebe o
  mesmo conflito da criação sequencial, nunca erro interno.
- **Dois administradores rebaixando ou desativando um ao outro ao mesmo tempo**, sendo os
  dois últimos: no máximo uma ação tem sucesso; a empresa termina com ao menos um
  administrador ativo.
- **Ação sobre visão desatualizada** (outra pessoa mudou a conta depois que a lista foi
  carregada): a ação vale sobre o estado atual; se o estado atual a tornar inválida
  (conta já desativada, por exemplo), é recusada com conflito e a tela atualiza a conta.
- **Ação repetida** (desativar conta já desativada, desbloquear conta não bloqueada): recusada
  com conflito informando a situação atual, sem novo registro de auditoria.
- **Conta bloqueada por tentativas inválidas**: aparece como bloqueada, com indicação de que
  o bloqueio é temporário e de quando termina; o administrador pode desbloqueá-la antes.
- **Conta bloqueada e desativada ao mesmo tempo**: a situação exibida é "desativada";
  reativar não desfaz um bloqueio administrativo anterior.
- **Administrador perde a permissão durante a tela aberta** (perfil trocado por outro
  administrador): a sessão é encerrada (troca de perfil encerra sessões) e a próxima
  operação pede nova entrada; ao voltar, sem permissão, o item "Contas" some e a rota mostra
  acesso negado.
- **Conta-alvo é a que está na outra aba do mesmo navegador**: encerrar as sessões dela leva
  a outra aba à nova entrada na próxima operação, como já acontece com o logout (D36).
- **Senha inicial fora da política**: recusada por campo com as regras que faltam, sem ecoar
  a senha; nada é criado.
- **Conta com senha provisória abre outra aba ou chama a API direto**: toda operação além de
  trocar a senha e sair é recusada no servidor; a interface leva à tela de troca em todas as abas.
- **Senha provisória redefinida de novo antes da troca**: vale só a mais recente; a anterior
  deixa de funcionar.
- **Conta com senha provisória bloqueada por tentativas** ao errar a senha atual na troca:
  segue a regra de bloqueio temporário; o administrador pode desbloquear ou redefinir.
- **Conta com senha definitiva bloqueada por tentativas ao errar a senha atual na troca**: o
  bloqueio encerra todas as sessões da conta (ADR 0002), inclusive a atual; a pessoa volta à
  entrada depois do término do bloqueio ou do desbloqueio pelo administrador.
- **Conta de suporte do mantenedor bloqueada ou desativada pelo cliente**: é permitido (a
  empresa é do cliente); reativar só pelo procedimento restrito, a pedido do cliente. Tentar
  redefinir senha, corrigir dados, trocar perfil ou encerrar sessões dela é recusado.
- **Senha provisória vencida**: a pessoa vê a orientação de pedir nova senha; o administrador
  redefine, e o novo prazo de 7 dias conta a partir da redefinição. Sessão aberta antes do
  vencimento não salva a troca: depois de vencida, a troca também é recusada.
- **Senha redefinida depois do primeiro acesso**: volta a ser provisória, mas não reabre a
  correção de nome e e-mail pelo administrador (vale só antes do primeiro acesso).
- **E-mail corrigido para um que já existe na empresa**: recusado com o mesmo conflito da
  criação; nada muda.
- **Comando de concessão individual usado depois da atualização**: o procedimento restrito
  informa que o comando foi substituído pela troca de perfil, sem efeito.
- **Perfil desconhecido ou que o próprio administrador não poderia atribuir**: recusado;
  nada muda.
- **Produto derivado sem nenhum módulo**: os perfis continuam válidos só com as permissões
  da fundação.
- **Busca sem resultado ou página além da última**: lista vazia com mensagem e caminho para
  limpar a busca ou voltar à primeira página; página inválida no endereço é tratada como
  a primeira.
- **Instalação inativa**: nenhuma rota de contas lê ou altera dados (FR-013 da 001); a casca
  mostra "Empresa indisponível".
- **Muitas contas** (milhares): a lista continua paginada e a busca responde dentro da meta
  de NFR-014.
- **Tema com o sistema sem preferência declarada**: o padrão é o tema claro.
- **Tema trocado em uma aba com outras abas da mesma conta abertas**: as outras abas passam
  ao novo tema na próxima revalidação da sessão, sem recarregar.
- **Largura entre os limites de faixa** e rotação do celular: a apresentação muda de
  variante sem perder estado digitado.
- **Navegador sem suporte a preferência de esquema de cor**: tema claro.

## Requirements *(mandatory)*

### Objetivos e escopo

#### Objetivos

- Tirar a administração rotineira de contas do servidor, sem enfraquecer autorização,
  auditoria nem isolamento por empresa.
- Introduzir perfis de acesso como forma de atribuir permissões.
- Oferecer tema claro e escuro e telas responsivas sob as restrições já vigentes (sem
  armazenamento no navegador, sem script ou estilo inline).
- Fixar padrões de frontend (casca fina, kit visual, consultas, estado, formulários) e a
  regra de base compartilhada antes do primeiro módulo de negócio.

#### Em escopo

- Telas e rotas de administração de contas da empresa (US8).
- Perfis de acesso fixos em código e as permissões novas da fundação.
- Ajustes no procedimento restrito para conviver com perfis (o primeiro administrador e a
  conta de suporte continuam nascendo por ele) e migração das contas existentes para perfis.
- Senha provisória com troca obrigatória e troca da própria senha a qualquer momento.
- Preferência de tema por conta (US9).
- Padrão de telas responsivas e kit visual aplicado às telas existentes e às de contas (US10).
- Decisão registrada sobre base compartilhada, com verificações de arquitetura (US11).
- Decisões técnicas de frontend listadas em FR-071 a FR-076.
- Revisão da ADR 0002 e do FR-033 da 001.

#### Fora de escopo

- Recuperação de senha por e-mail ou link, envio de e-mail de qualquer tipo.
- Cadastro aberto (autoatendimento), convite por link.
- Login social, SSO, MFA.
- Conta compartilhada entre empresas, administração central de várias empresas.
- Edição de perfis pela interface e criação de perfis em tempo de execução (o desenho fica
  preparado para isso, FR-035).
- Exclusão definitiva de contas (ver FR-045).
- Consulta do histórico de operações pela interface (continua pelo procedimento restrito).
- Administração de empresas (instalação, ativação), que continua no procedimento restrito.

### Functional Requirements

#### Perfis de acesso e permissões (US8)

- **FR-035**: A fundação DEVE oferecer **perfis de acesso**: conjuntos nomeados de permissões
  do catálogo efetivo (fundação e módulos compostos), declarados em código, com código estável
  e nome de exibição em pt-BR. Perfis NÃO DEVEM ser criados, editados ou removidos em tempo
  de execução nesta etapa; produto derivado acrescenta ou ajusta perfis em código.
  O desenho DEVE deixar aberto, para etapa futura, o cadastro de perfis personalizados por
  empresa (guardados no banco da própria empresa, com permissões escolhidas do catálogo),
  convivendo com os perfis fixos: a referência da conta ao perfil, a verificação de
  permissões, as regras de escalada (FR-039) e de último administrador (FR-048) NÃO DEVEM
  depender de o perfil estar em código, e o perfil Administrador continua fixo e não
  editável. A decisão e esse caminho DEVEM ficar registrados no plano.
- **FR-036**: A fundação DEVE declarar pelo menos dois perfis iniciais:
  - **Administrador**: todas as permissões do catálogo efetivo, inclusive as de módulos
    compostos, sem lista mantida à mão.
  - **Usuário**: consultar o próprio contexto de acesso (`foundation.context.read`) e as
    permissões que cada módulo composto declarar para esse perfil.
  Cada módulo DEVE poder declarar em quais perfis suas permissões entram, além do
  Administrador, sem alterar código da fundação.
- **FR-037**: O catálogo da fundação DEVE ganhar duas permissões, seguindo o padrão de
  nomes do catálogo existente (`foundation.context.read`):
  - `foundation.accounts.read`: listar e consultar contas da empresa.
  - `foundation.accounts.manage`: criar contas e executar as ações de alteração da US8.
  As duas entram só no perfil Administrador por padrão. Códigos publicados seguem as regras
  de catálogo fechado da 001 (nunca reutilizados nem renomeados sem migração de dados).
- **FR-038**: Cada conta DEVE ter exatamente um perfil de acesso, e suas permissões efetivas
  DEVEM ser só as do perfil, calculadas a partir da declaração em código a cada verificação
  (permissão acrescentada a um perfil chega a todas as contas com esse perfil, sem migração
  de dados). Concessões individuais de permissão deixam de existir, inclusive pelo
  procedimento restrito (FR-060).
- **FR-039**: Ninguém DEVE conseguir atribuir a uma conta, ao criar ou ao trocar o perfil,
  um perfil que contenha permissão que o próprio autor não tenha, nem alterar conta cujo
  perfil contenha permissão que ele não tenha (sem escalada de privilégio).

#### Contas pela interface (US8)

- **FR-040**: Um administrador DEVE conseguir criar uma conta informando nome de exibição
  (1 a 120 caracteres), e-mail de login (até 254 caracteres, formato válido), perfil de
  acesso e senha inicial com confirmação. A conta pertence somente à empresa da instalação.
- **FR-041**: O e-mail de login DEVE ser único dentro da empresa, comparado sem distinção de
  maiúsculas e minúsculas e sem espaços nas pontas, incluindo contas desativadas. O mesmo
  e-mail em outra empresa NÃO DEVE ser considerado nem consultado (bancos separados, ADR 0001).
- **FR-042**: A senha inicial e a redefinida DEVEM seguir a mesma política do procedimento
  restrito (hoje: 12 a 128 caracteres, com maiúscula, minúscula, dígito e símbolo). A tela
  DEVE mostrar as regras antes do envio; o servidor DEVE recusar por campo, sem ecoar a senha.
  A senha inicial e a redefinida DEVEM ser **provisórias** (FR-057): a pessoa as recebe do
  administrador por canal próprio (a aplicação não envia e-mail) e é obrigada a trocá-las
  no primeiro acesso.
- **FR-043**: Um administrador DEVE conseguir listar as contas da empresa com busca por parte
  do nome ou do e-mail, filtro por situação (ativa, bloqueada, desativada) e por perfil,
  filtro por tempo sem acesso (nunca entrou, mais de 30 dias, mais de 90 dias), ordenação por
  nome ou por último acesso e paginação. Cada item mostra nome, e-mail, perfil, situação (com
  o término, quando o bloqueio for temporário), marca de suporte quando houver, data de
  criação e **último acesso** (data da última entrada bem-sucedida, ou "nunca entrou"). O
  último acesso guarda só a data, sem IP, dispositivo ou local, e é gravado na entrada, não a
  cada requisição. Contas existentes antes desta etapa mostram "sem registro" até a próxima
  entrada. Busca, filtros, ordenação e
  página DEVEM ficar no endereço da tela.
- **FR-044**: Um administrador DEVE conseguir, sobre outra conta: trocar o perfil, bloquear,
  desbloquear, desativar, reativar, redefinir a senha e encerrar todas as sessões. Ações
  destrutivas (bloquear, desativar, redefinir senha, encerrar sessões, rebaixar perfil)
  DEVEM pedir confirmação na interface, informando o efeito sobre as sessões.
  Bloquear e desativar DEVEM exigir um **motivo** escolhido numa lista fixa declarada em código
  (desligamento, afastamento, suspeita de uso indevido, outro), sem texto livre; motivo
  ausente ou desconhecido é recusado por campo. O motivo vigente aparece no detalhe da conta.
  O administrador DEVE conseguir corrigir o nome de exibição e o e-mail de login de outra
  conta **somente enquanto ela nunca tiver concluído a troca da senha provisória da criação**
  (nunca entrou de fato; contas existentes antes desta etapa contam como já acessadas); a correção de e-mail respeita FR-041, e o registro no histórico
  guarda o valor anterior e o novo. Depois do primeiro acesso, o servidor DEVE recusar essas
  correções pelo administrador (409, depende do estado da conta), e o e-mail de login não muda mais por nenhum caminho.
  Sobre a **conta de suporte** (FR-050), o administrador só DEVE conseguir bloquear,
  desbloquear e desativar; redefinir senha, corrigir dados, trocar perfil, encerrar sessões e
  reativar DEVEM ser recusados no servidor (422) e não oferecidos na interface, ficando só
  para o procedimento restrito.
- **FR-045**: "Remover" uma conta DEVE ser desativação: a conta e o histórico ligado a ela
  ficam preservados e o e-mail continua reservado. Não DEVE existir exclusão definitiva pela
  interface nem pela API nesta etapa; anonimização ou exclusão por obrigação legal fica para
  decisão própria do produto derivado.
- **FR-046**: Situação da conta:
  - **Ativa**: pode entrar.
  - **Bloqueada**: não pode entrar; por bloqueio administrativo (até ser desbloqueada) ou
    por tentativas inválidas (temporário, regra existente da 001). Desbloquear remove os dois.
  - **Desativada**: não pode entrar; prevalece sobre o bloqueio na exibição.
  Reativar NÃO DEVE desfazer bloqueio administrativo anterior, e desbloquear NÃO DEVE
  reativar conta desativada. Reativar DEVE exigir, na mesma ação, uma senha provisória nova
  (FR-042, FR-057); a senha anterior à desativação NÃO DEVE voltar a valer. Desbloquear
  mantém a senha atual.
- **FR-047**: Bloquear, desativar, trocar o perfil e redefinir a senha DEVEM encerrar todas
  as sessões da conta-alvo na mesma operação; encerrar sessões só encerra as sessões.
  Desbloquear e reativar NÃO DEVEM restaurar sessões encerradas (ADR 0002).
- **FR-048**: A empresa NÃO DEVE ficar sem **administrador ativo** (conta ativa, sem bloqueio
  administrativo, com perfil Administrador). Toda ação que levaria a isso DEVE ser recusada,
  inclusive sob ações simultâneas, pela interface e pelo procedimento restrito. Bloqueio
  temporário por tentativas não tira a condição de administrador ativo.
- **FR-049**: Nenhuma conta DEVE, pela administração, trocar o próprio perfil, bloquear-se,
  desativar-se, redefinir a própria senha ou encerrar as próprias sessões. A interface NÃO
  DEVE oferecer essas ações na própria conta, e o servidor DEVE recusá-las.
- **FR-050**: Na preparação de cada empresa, o procedimento restrito DEVE criar duas contas
  com perfil Administrador e senha provisória: a do **administrador do cliente** e uma
  **conta de suporte** individual do mantenedor naquela empresa. As senhas são digitadas pelo
  operador no momento (prompt ou entrada redirecionada, ADR 0002 G32), guardadas pelo
  mantenedor fora do repositório e trocadas no primeiro acesso. NÃO DEVE existir conta,
  login ou senha padrão criados por migration, imagem, configuração versionada ou semente
  de dados, nem conta com acesso a mais de uma empresa: o acesso do mantenedor a várias
  empresas é uma conta de suporte por empresa mais o procedimento restrito de cada
  instalação. A conta de suporte DEVE ser marcada como tal na criação (só pelo
  procedimento restrito), aparecer identificada na lista de contas e ter as restrições de
  FR-044. O procedimento restrito DEVE continuar capaz de criar ou promover um
  administrador para recuperar o acesso, respeitando FR-048. O guia de preparação de
  empresa DEVE descrever esses passos.
- **FR-051**: Toda ação de alteração bem-sucedida da US8 DEVE gravar, na mesma transação,
  exatamente um registro imutável no histórico de operações de acesso, com o tipo da ação,
  a conta-alvo, a conta autenticada como autor (distinguível de operador da CLI e do
  agendador), o perfil anterior e o novo quando houver, o motivo do bloqueio ou da desativação quando
  houver, e a correlação. Falha ao gravar o
  registro DEVE impedir o sucesso. NÃO DEVEM ser gravados senha, hash, ticket, cookie ou
  dado de sessão. Recusas (permissão, regra, conflito) DEVEM ficar no log com correlação e
  sem dado pessoal, sem registro de sucesso no histórico.
- **FR-052**: Toda rota de contas DEVE verificar sessão, instalação ativa e permissão no
  servidor **antes** de ler qualquer dado de conta; conta inexistente e conta sem permissão
  de leitura NÃO DEVEM ser distinguíveis por quem não tem permissão. Mutações DEVEM exigir
  o token antifalsificação (CSRF) já usado pela fundação.
- **FR-053**: Erros DEVEM seguir a ADR 0003, com códigos estáveis de prefixo `CONTA_`:
  conflito com o estado atual (e-mail já cadastrado, último administrador, situação que já
  é a pedida, alteração concorrente, correção de nome ou e-mail depois do primeiro acesso,
  senha provisória vencida na troca) é 409; violação que nenhum estado tornaria aceitável
  (ação sobre a própria conta, perfil que o autor não pode atribuir, ação vedada sobre a conta
  de suporte) é 422; entrada
  malformada é 400 por campo. A lista final de códigos é fixada no plano e no contrato.
- **FR-054**: A navegação da casca DEVE mostrar o item "Contas" somente quando o contexto de
  acesso devolvido pela API contiver `foundation.accounts.read` (apresentação, ADR 0007 §4);
  ações de alteração aparecem só com `foundation.accounts.manage`. Isso NÃO DEVE substituir a
  verificação no servidor. As novas rotas raiz da fundação (contas, minha conta e troca de senha)
  DEVEM entrar na lista de ids reservados de módulo.
- **FR-055**: O contrato HTTP das rotas de contas e de perfis DEVE ser publicado no OpenAPI
  da fundação no mesmo conjunto de trabalho, com sucesso e cada erro declarado; deve existir
  um arquivo de requisições de exemplo das rotas de contas, sem segredos nem dados reais.
- **FR-056**: A mudança DEVE ser registrada como revisão da ADR 0002 (administração deixa de
  ser só local), com o aumento da superfície de ataque e as mitigações (permissão por
  operação, CSRF, sessão revalidada a cada operação, sem escalada, último administrador,
  auditoria atômica, senha provisória, limite de taxa onde o plano indicar), e o FR-033 da
  001 DEVE ser atualizado para dizer que a administração rotineira também ocorre pela
  interface, que permissões vêm só do perfil e que a troca da própria senha passa a existir.

#### Senha provisória, troca da própria senha e migração (US8)

- **FR-057**: Toda senha definida por outra pessoa (criação e redefinição, pela interface ou
  pelo procedimento restrito) DEVE ser provisória. Conta com senha provisória, depois de
  entrar, só DEVE conseguir trocar a própria senha, sair e ler o mínimo para a tela de troca
  (dados da própria conta e da empresa); qualquer outra operação protegida DEVE ser recusada no servidor com código estável até a troca, e a interface DEVE levar
  direto à tela de troca, sem mostrar a casca com dados. A senha provisória DEVE vencer 7 dias
  depois de definida (instante do servidor); vencida, ela NÃO DEVE autenticar: entrada com a
  senha provisória correta mas vencida é recusada com código estável que orienta pedir nova
  senha ao administrador, e senha errada continua com a resposta genérica da 001. A lista de
  contas DEVE indicar senha provisória pendente e vencida.
- **FR-058**: Qualquer conta autenticada DEVE conseguir trocar a própria senha a qualquer
  momento, pela barra do usuário ("Trocar minha senha"), informando a senha atual, a nova e a
  confirmação. A nova DEVE seguir a política de FR-042 e ser diferente da atual. Senha atual
  errada DEVE ser recusada sem revelar detalhe e contar como tentativa inválida para o
  bloqueio temporário da 001. A troca DEVE encerrar as outras sessões da conta e substituir
  a sessão atual por uma nova, sem pedir nova entrada; DEVE exigir CSRF e gerar um registro
  no histórico com a própria conta como autora, sem senha. Pelo mesmo caminho ("Minha
  conta"), a pessoa DEVE conseguir corrigir o próprio nome de exibição (1 a 120 caracteres),
  com registro no histórico do valor anterior e do novo; o próprio e-mail NÃO DEVE ser
  alterável.
- **FR-059**: A migração de dados desta etapa DEVE atribuir um perfil a toda conta existente
  com o perfil Usuário como padrão; nenhuma conta vira Administrador pela migração, e a
  promoção é feita depois pelo procedimento restrito. As concessões individuais existentes DEVEM ser
  removidas pela migração, e o guia de atualização DEVE comparar contas e permissões antes e
  depois. Senhas de contas existentes NÃO DEVEM passar a provisórias pela migração.
- **FR-060**: O procedimento restrito DEVE: exigir o perfil em `conta criar`; ganhar um
  comando para trocar o perfil de uma conta, que substitui `permissao conceder` e
  `permissao revogar` (removidos); gravar senhas provisórias em `conta criar`,
  `conta redefinir-senha` e `conta reativar` (que passa a pedir a senha provisória nova); mostrar perfil e senha provisória pendente em `acesso revisar`.
  A regra de FR-048 vale também para ele, e cada ação continua com um registro atribuído ao
  operador individual.

#### Tema claro e escuro (US9)

- **FR-061**: A interface DEVE oferecer três opções de tema: **Sistema** (padrão, segue a
  preferência do sistema operacional e acompanha mudanças dela com a página aberta),
  **Claro** e **Escuro**. Sem preferência declarada pelo sistema, vale o claro.
- **FR-062**: A escolha DEVE ser feita pela barra do usuário na casca, ao lado do nome e do
  "Sair", por controle acessível por teclado e que anuncie a opção atual. As telas sem
  sessão (entrada, carregando, indisponível) seguem a preferência do sistema, sem alternância.
- **FR-063**: A escolha DEVE ser salva no servidor como preferência da própria conta e
  devolvida junto dos dados da conta autenticada; NÃO DEVE ser guardada em armazenamento do
  navegador, cookie de preferência ou estado persistido (D36). Mudar o tema DEVE seguir as
  regras das demais mutações (CSRF, sessão válida) e não gera registro no histórico de
  operações de acesso. Se a gravação falhar, a aba DEVE voltar ao tema anterior e avisar.
- **FR-064**: Nenhum conteúdo autenticado DEVE aparecer no tema errado antes do tema da conta
  ser aplicado; a troca pode acontecer só enquanto a tela de carregamento é exibida. Isso
  DEVE funcionar sem script ou estilo inline (CSP vigente).
- **FR-065**: As cores DEVEM vir de um conjunto central de tokens com valor para cada tema,
  e todas as telas e estados (inclusive erro, foco, desabilitado e diálogo de nova entrada)
  DEVEM ter contraste WCAG 2.2 AA nos dois temas, verificado automaticamente.

#### Layout responsivo e kit visual (US10)

- **FR-066**: Cada tela DEVE funcionar de 320 px a pelo menos 1920 px de largura sem rolagem
  horizontal (exceto conteúdo que exija duas dimensões), com as mesmas informações e ações em
  todas as larguras, e continuar utilizável com zoom de 200%.
- **FR-067**: Quando a estrutura muda entre celular e computador (por exemplo, tabela ×
  lista de cartões), só uma variante DEVE estar presente na árvore de acessibilidade por vez:
  nenhuma informação ou rótulo anunciado duas vezes. Trocar de largura NÃO DEVE perder estado
  digitado, filtro ou página.
- **FR-068**: Telas DEVEM ser cascas finas (buscam dados, tratam estados e orquestram ações);
  a apresentação DEVE ficar em componentes da própria tela, separados em variante de
  celular e de computador só quando a estrutura muda. Um kit de componentes exclusivamente
  visuais (botão, campo, cartão, tabela, selo de situação e afins), sem regra de negócio nem
  acesso a dados, DEVE servir a todas as telas. O padrão DEVE ser aplicado às telas
  existentes e às telas de contas, e a lista fechada de nomes de pasta DEVE ser atualizada
  com os nomes novos.

#### Base compartilhada (US11)

- **FR-069**: DEVE existir uma decisão registrada em ADR que defina, no backend e no
  frontend: o que é base compartilhada (biblioteca técnica sem regra de negócio), o que é
  fundação e o que é módulo; onde cada um mora; quem pode depender de quem; e como a regra é
  verificada. A decisão DEVE ser coerente com a ADR 0005 e com a ADR 0007 §2 e §4, ou
  revisá-las de forma explícita.
- **FR-070**: As regras de dependência da decisão DEVEM ser verificadas automaticamente no
  CI, no backend e no frontend, com teste que falha quando uma dependência proibida é
  introduzida.

#### Decisões técnicas de frontend desta etapa

- **FR-071**: O plano DEVE decidir, no início da etapa, como os tipos do contrato HTTP chegam
  ao frontend (gerados do OpenAPI por uma ferramenta compatível com a versão de TypeScript
  em uso, ou mantidos à mão com verificação), conforme a ADR 0006 §2, e registrar a decisão.
- **FR-072**: O plano DEVE revisar a ADR 0006 §1 com um guia de consultas a dados do
  servidor: chaves por recurso começando pelo dono (todas, listas, lista com parâmetros,
  detalhe), opções de consulta reutilizáveis, seletores testados, paginação sem piscar a
  lista anterior, mutações que invalidam só o prefixo da coleção afetada, sem persistência e
  sem identidade do usuário na chave. A lista de contas é o primeiro caso.
- **FR-073**: O plano DEVE registrar uma tabela de decisão de estado do frontend (ADR 0006
  §4): dados do servidor, sessão e conta (incluindo a preferência de tema), estado local de
  tela, estado no endereço (filtros, paginação, aba) e estado compartilhado entre telas.
- **FR-074**: O plano DEVE decidir como formulários e validação de resposta são feitos (o
  cadastro de conta é o primeiro formulário além da entrada), comparando o que já existe com
  bibliotecas candidatas quanto a compatibilidade, CSP e orçamento de JS. Dependência nova só
  com aprovação (Constituição X).
- **FR-075**: O primeiro componente composto exigido pelas telas desta etapa (seleção de
  perfil, menu de ações, aviso) DEVE disparar a avaliação curta prevista na ADR 0006 §3, com
  os critérios bloqueantes dela, e o resultado DEVE revisar a ADR.
- **FR-076**: Os testes ponta a ponta DEVEM conseguir simular falhas da API (indisponível,
  limite de taxa, conflito) por um apoio comum, e as telas de contas DEVEM ter cenários
  ponta a ponta para essas falhas.

### Non-Functional Requirements

- **NFR-014**: Com 5.000 contas na empresa, a primeira página da lista e cada busca DEVEM
  aparecer em até 1 segundo em 95% das vezes no ambiente de validação.
- **NFR-015**: O JS inicial DEVE continuar dentro do orçamento vigente (NFR-013 da 001); as
  telas de administração não precisam estar no carregamento inicial.
- **NFR-016**: Todas as telas novas e alteradas DEVEM cumprir WCAG 2.2 AA nos dois temas e
  nas larguras de FR-066, sem violação séria ou crítica na verificação automática.
- **NFR-017**: Nenhuma rota de contas DEVE registrar em log e-mail, nome, senha, IP ou
  identificador de sessão; a investigação usa correlação e o histórico de operações.
- **NFR-018**: Isolamento: os testes DEVEM provar, com dois bancos de empresa, que contas,
  perfis e preferências de uma empresa não aparecem nem são alteráveis pela outra, inclusive
  com o mesmo e-mail nas duas.

### Restrições vinculantes

- Nada no armazenamento do navegador (D36); CSP `style-src 'self'`, sem script ou estilo
  inline.
- `retry: false` em consultas e mutações; mutação nunca é repetida automaticamente (ADR 0006 §1).
- Dependência nova só com justificativa aprovada (Constituição X); pins exatos, sem `overrides`.
- Migração de esquema incremental (a migration inicial está congelada desde a L4, FR-015).
- Problem Details com `code` estável e `traceId` (ADR 0003).

### Key Entities *(include if feature involves data)*

- **Conta**: pessoa que entra na empresa. Nome de exibição, e-mail de login único na
  empresa, perfil de acesso, situação (ativa, bloqueada, desativada; bloqueio administrativo
  ou temporário), preferência de tema, indicação de senha provisória pendente, marca de conta de suporte, data do último acesso, dados de auditoria de
  criação e alteração.
- **Perfil de acesso**: conjunto nomeado e fixo em código de permissões do catálogo efetivo,
  com código estável e nome em pt-BR. Administrador e Usuário na fundação; produto derivado
  e módulos ampliam em código.
- **Permissão**: código do catálogo fechado (fundação e módulos); ganha
  `foundation.accounts.read` e `foundation.accounts.manage`.
- **Sessão**: sessão autenticada da conta (001); encerrada pelas ações de FR-047.
- **Registro de operação de acesso**: histórico imutável (001), agora com autoria de conta
  autenticada pela interface, além de operador da CLI e agendador; novos tipos para bloquear,
  desbloquear, trocar perfil, trocar a própria senha e corrigir nome ou e-mail; concessão e revogação individual de
  permissão deixam de ser geradas (registros antigos ficam preservados).
- **Motivo de bloqueio ou desativação**: lista fixa em código (desligamento, afastamento,
  suspeita de uso indevido, outro), gravada no histórico e exibida no detalhe da conta.
- **Preferência de tema**: Sistema, Claro ou Escuro, por conta.
- **Decisão de base compartilhada**: ADR com categorias, lugares e regras de dependência
  verificadas.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-010**: Um administrador cria uma conta e a pessoa nova consegue entrar em até
  3 minutos no total, sem acesso ao servidor nem ao procedimento restrito.
- **SC-011**: 100% das ações de alteração da US8 bem-sucedidas geram exatamente um registro
  no histórico com o administrador autenticado como autor, e 0 registros ou logs contêm senha,
  hash ou dado de sessão (conferido por teste).
- **SC-012**: Em 100% dos cenários testados, inclusive ações simultâneas, a empresa termina
  com ao menos um administrador ativo, e 0 ações sobre a própria conta têm sucesso.
- **SC-013**: Para 100% das rotas de contas, conta sem a permissão exigida recebe acesso
  negado sem nenhum dado de conta, e mutação sem token antifalsificação não produz efeito.
- **SC-014**: Em 100% das telas, nos dois temas, a verificação automática de acessibilidade
  não acha violação séria ou crítica; em recarga com tema salvo diferente do sistema, 0
  quadros de conteúdo autenticado aparecem no tema errado.
- **SC-015**: Em 100% das telas, com 320 px e 1280 px de largura, não há rolagem horizontal,
  todas as informações e ações existem, e cada uma é anunciada uma única vez pelo leitor de
  tela.
- **SC-016**: O JS inicial fica dentro do orçamento vigente depois de toda a etapa.
- **SC-017**: A decisão de base compartilhada está registrada em ADR, e cada regra de
  dependência dela tem verificação automática que falha quando violada, no backend e no
  frontend.
- **SC-018**: Em 100% dos testes, conta com senha provisória não executa nenhuma operação
  além de trocar a senha e sair, e uma pessoa nova troca a senha provisória e chega a "Meu
  acesso" em até 1 minuto.
- **SC-019**: Uma empresa preparada pelo guia tem exatamente duas contas Administrador (cliente
  e suporte) com senha provisória, e a busca no repositório, nas imagens e nas migrations não
  encontra conta ou senha padrão.
- **SC-020**: SC-001 a SC-009 da 001 continuam aceitos como regressão obrigatória.

## Assumptions

- **Escopo de interface**: o kit visual é código próprio sobre utilitárias de estilo, no
  padrão "código copiado" (ADR 0006 §3), sem pacote de UI kit.
- **Perfis fixos na L5**: perfis personalizados por empresa exigem guardar perfis no banco,
  tela própria, regras de perfil em uso e auditoria (porte de uma história inteira); ficam
  para etapa futura, com o caminho preservado por FR-035.
- **Permissões com nomes em inglês**: o catálogo existente usa `foundation.context.read`;
  as novas seguem o mesmo padrão (`foundation.accounts.*`) em vez de `foundation.contas.*`,
  para não misturar idiomas no mesmo catálogo.
- **Sem reautenticação extra** para ações sensíveis: a sessão já expira por inatividade (30
  minutos por padrão) e é revalidada a cada operação. Pode ser reavaliado na revisão da ADR
  0002.
- **Sem exclusão definitiva**: o histórico de operações referencia autor e alvo; excluir
  quebraria a auditoria. Obrigação legal de anonimização fica com o produto derivado.
- **Tema antes da entrada** segue o sistema: sem conta não há onde salvar, e nada pode
  ficar no navegador.
- **Tema nas outras abas** muda na próxima revalidação da sessão, pelo mecanismo existente,
  sem canal novo.
- **Paginação**: 20 contas por página por padrão; o plano pode ajustar.
- **Conta de suporte identificada**: é uma conta Administrador marcada como suporte, com nome
  que a identifique (por exemplo "Suporte <produto>"), visível ao cliente na lista e no
  histórico; a marca não dá permissão extra, só restringe o que o cliente faz sobre ela.
- **Roteiros e E2E**: os roteiros que criam contas pela CLI (quickstart, E2E) passam a fazer a
  troca da senha provisória no primeiro login, pelo mesmo caminho da pessoa.
- **Ambiente de validação**: as empresas A e B da homologação recebem a migração incremental
  desta etapa pelo procedimento de atualização da L4; os dados lá são sintéticos.
- **Dependências**: autenticação, sessão, histórico de operações, procedimento restrito,
  casca e composição de módulos entregues na 001 são reutilizados.
