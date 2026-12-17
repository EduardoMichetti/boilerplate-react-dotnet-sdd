# Contrato da interface — L5 (contas, minha conta, tema, responsivo)

**Date**: 2026-12-15 | **Status**: alvo L5, não implementado.
**Base**: [ui.md da 001](../../001-fullstack-foundation/contracts/ui.md). Casca, estados, erros
por categoria, nova entrada, várias abas, acessibilidade e privacidade continuam como lá,
salvo o que esta página acrescenta ou revisa.
**References**: [spec US8–US10, FR-040–FR-068](../spec.md), [pesquisa D53–D56, D67–D72](../research.md),
[contrato alvo](openapi-alvo.json), [operações](operations.md).

Somente pt-BR. Textos são a intenção; a redação final pode variar sem mudar a categoria. A
interface apresenta o que a API responde: ações oferecidas vêm de `availableActions`, itens de
navegação das permissões de `/context`; o servidor continua a barreira.

## 1. Rotas (acrescentadas)

| URL | Casca | Comportamento |
|---|---|---|
| `/contas` | dentro | lista; exige `foundation.accounts.read` em `/context`, senão “Sem permissão” (403 da API também leva a esse estado) |
| `/contas/nova` | dentro | formulário de criação; exige `foundation.accounts.manage`, senão “Sem permissão” |
| `/contas/:id` | dentro | detalhe com ações; id inválido ou 404 → “Conta não encontrada” com link para a lista |
| `/minha-conta` | dentro | nome (editável), e-mail (só leitura), perfil, tema, link “Trocar minha senha” |
| `/minha-conta/senha` | dentro | trocar a própria senha |
| `/trocar-senha` | fora (layout simples) | troca obrigatória da senha provisória (§4); com senha definitiva, redireciona para `/contexto` |

Telas de contas e minha conta são carregadas sob demanda (`React.lazy`), com o indicador de
carregamento dentro do `<main>`.

## 2. Casca (revisões)

| Parte | Mudança |
|---|---|
| Navegação | item **“Contas”** (`/contas`) depois de “Meu acesso”, só com `foundation.accounts.read` em `permissions`; nas três faixas da 001 |
| Barra do usuário | nome do usuário vira link para **“Minha conta”**; ao lado, seletor **“Tema”** (`<select>` nativo com rótulo visível: Sistema, Claro, Escuro) e **Sair**; abaixo de `md`, nome, tema e Sair vão para o topo do painel “Menu”. Link **“Trocar minha senha”** em “Minha conta” |
| Avisos | região de avisos (Toast) nas telas de contas e minha conta; aviso de tema não salvo com `role="alert"` na barra |

## 3. Telas de contas

### 3.1 Lista (`/contas`)

- **Barra de filtros**: busca (nome ou e-mail, envio com Enter ou botão “Buscar”), situação
  (Todas, Ativa, Bloqueada, Desativada), perfil (Todos + perfis de `GET /profiles`), último
  acesso (Qualquer, Nunca entrou, Mais de 30 dias, Mais de 90 dias), ordem (Nome, Último
  acesso). Selects nativos. Botão “Limpar filtros”.
- **Endereço**: `?busca=&situacao=ativa|bloqueada|desativada&perfil=<codigo>&acesso=nunca|30|90&ordem=nome|acesso&pagina=N`.
  Valor inválido é ignorado (vira o padrão); página inválida vira 1. Mudar filtro volta à
  página 1. Voltar e recarregar mantêm a visão.
- **Itens** (mesmas informações nas duas variantes): nome, e-mail, perfil, selo de situação
  (com “até 14:35” no bloqueio temporário), selo “Suporte”, selo de senha (“Senha provisória
  pendente” ou “Senha provisória vencida”), criada em, último acesso (“15/12/2026”, “Nunca
  entrou” ou “Sem registro”). Nome é link para o detalhe. Ações (menu “Ações da conta de
  <nome>”) só com `foundation.accounts.manage`, com as mesmas opções do detalhe.
- **Variantes** (D68): ≥ `lg`, `<table>` com `<caption>` visualmente oculta, `<th scope="col">`
  e nome como `<th scope="row">`; < `lg`, lista de cartões (`<ul>` de `<li>` com `<article>`
  e título). Só a variante da largura atual é montada.
- **Paginação**: “Página N de M”, anterior/próxima e total de contas; a página anterior fica
  visível e esmaecida enquanto a próxima carrega (`aria-busy` na região).
- **Vazio**: sem contas na busca → “Nenhuma conta encontrada” + “Limpar filtros”; página além
  da última → “Esta página não existe” + “Ir para a primeira página”.
- Botão **“Nova conta”** só com `foundation.accounts.manage`.

### 3.2 Criação (`/contas/nova`)

Campos: nome de exibição, e-mail de login, perfil (`<select>` nativo só com perfis
`assignable`), senha inicial e confirmação. Regras da senha visíveis antes do envio (12 a 128
caracteres, maiúscula, minúscula, número e símbolo) e aviso “A pessoa vai trocar esta senha no
primeiro acesso; ela vale por 7 dias. Entregue-a por um canal seguro.” Validação no cliente
(Zod) igual à do servidor; erros por campo ligados por `aria-describedby`, foco no primeiro
campo com erro. Sucesso: aviso “Conta criada” e navegação para o detalhe.

### 3.3 Detalhe (`/contas/:id`)

Mostra tudo do item mais: bloqueio administrativo e motivo, desativação e motivo (ou
“Definido pelo procedimento restrito”), prazo da senha provisória, primeiro acesso concluído,
última alteração. Ações: botões/menu conforme `availableActions`; nenhuma ação na própria conta
(com o texto “Para alterar a sua conta, use Minha conta”).

| Ação | Interação | Confirmação (`<dialog>`, D56) |
|---|---|---|
| Corrigir dados | formulário inline de nome e e-mail | — |
| Trocar perfil | `<select>` de perfis `assignable` + “Salvar” | sempre que o perfil novo tiver menos permissões que o atual (rebaixar): “As sessões de <nome> serão encerradas.” Outras trocas também encerram sessões e avisam no texto do botão |
| Bloquear | motivo obrigatório (`<select>` com os quatro motivos) | “Bloquear <nome>? As sessões serão encerradas e a pessoa não poderá entrar até ser desbloqueada.” |
| Desbloquear | botão | — |
| Desativar | motivo obrigatório | “Desativar <nome>? As sessões serão encerradas. O e-mail continua reservado; para voltar, reative a conta.” |
| Reativar | senha provisória nova + confirmação | — (o formulário já é explícito) |
| Redefinir senha | senha provisória nova + confirmação | “Redefinir a senha de <nome>? As sessões serão encerradas e a pessoa vai trocar a senha no próximo acesso.” |
| Encerrar sessões | botão | “Encerrar todas as sessões de <nome>? A pessoa precisará entrar de novo.” |

Sucesso: aviso (Toast, `role="status"`) e detalhe atualizado com a resposta.

### 3.4 Erros das telas de contas

| Resposta | Comportamento |
|---|---|
| 400 `INPUT_INVALID` | erros por campo (chaves de `errors`); campos de senha limpos |
| 409 `CONTA_EMAIL_JA_CADASTRADO` | erro no campo e-mail: “Já existe uma conta com este e-mail nesta empresa (inclusive desativada).” |
| 409 `CONTA_ULTIMO_ADMINISTRADOR` | “A empresa precisa de ao menos um administrador ativo.” |
| 409 `CONTA_SITUACAO_JA_APLICADA`, `CONTA_DESATIVADA`, `CONTA_ALTERACAO_CONCORRENTE`, `CONTA_PRIMEIRO_ACESSO_CONCLUIDO` | mensagem da categoria (“A conta mudou desde que a tela foi carregada.” e afins) e detalhe recarregado |
| 422 `CONTA_*` | mensagem da regra (“Esta ação não é permitida para a conta de suporte.”, “Você não pode atribuir um perfil com permissões que você não tem.”...) |
| 404 `CONTA_NAO_ENCONTRADA` | “Conta não encontrada” com link para a lista |
| 403 `TENANT_ACCESS_DENIED` | estado “Sem permissão” no `<main>` (lista) ou aviso na ação; não abre diálogo |
| 429 `RATE_LIMITED` | “Muitas ações em pouco tempo. Tente novamente em cerca de N minuto(s).” (de `Retry-After`), sem reenvio automático |
| 503 / rede | mensagem de indisponibilidade com referência copiável e “Tentar de novo” (manual) |
| 401, 403 `PASSWORD_CHANGE_REQUIRED`, 409 `TENANT_UNAVAILABLE` | tratados pelo provedor de sessão (nova entrada, troca obrigatória, empresa indisponível) |

Mutação nunca é repetida automaticamente; gravação não enviada segue a regra da 001
(`ErroGravacaoNaoEnviada`).

## 4. Senha provisória e troca da própria senha

- **Troca obrigatória** (`/trocar-senha`, estado `trocaSenhaObrigatoria`, D72): sem casca e
  sem dados além do nome da empresa e da conta. Campos: senha atual (a provisória), nova,
  confirmação; regras visíveis; “Sair”. Sucesso → `/contexto` sem nova entrada. Vale em todas
  as abas da conta (403 `PASSWORD_CHANGE_REQUIRED` leva ao mesmo estado).
- **Provisória vencida** com sessão aberta (`provisionalExpired`): só “Sua senha provisória
  venceu. Peça uma nova senha ao administrador da empresa.” e “Sair”.
- **Login com provisória vencida** (401 `AUTH_PASSWORD_EXPIRED`): na entrada e no diálogo de
  nova entrada, “Sua senha provisória venceu. Peça uma nova senha ao administrador da empresa.”
- **Trocar minha senha** (`/minha-conta/senha`): mesmos campos; sucesso → aviso “Senha
  trocada. As outras sessões foram encerradas.” e permanece logado. 422
  `CONTA_SENHA_ATUAL_INCORRETA` → erro no campo senha atual (“Senha atual incorreta.”), sem
  detalhe; 422 `CONTA_SENHA_IGUAL_ATUAL` → erro no campo nova; bloqueio temporário
  resultante → 401 na próxima operação → nova entrada (regra da 001).
- **Minha conta** (`/minha-conta`): nome editável com “Salvar” (sucesso atualiza o cabeçalho);
  e-mail como texto, sem campo.

## 5. Tema (D67)

- Telas sem sessão (carregando, indisponível, entrada, saída por outra aba): seguem o sistema,
  sem seletor.
- Autenticado: tema da conta aplicado antes da casca aparecer; a troca acontece com a tela de
  carregamento à vista. “Sistema” acompanha mudanças do sistema com a página aberta.
- Troca pelo seletor: aplica na hora; falha ao salvar → volta ao anterior e mostra “Não foi
  possível salvar o tema. Tente de novo.” (`role="alert"`). Outras abas passam ao novo tema
  na próxima revalidação.
- Todas as cores vêm dos tokens; contraste AA nos dois temas para texto, bordas de campo,
  foco, erro, desabilitado, selos e diálogos.

## 6. Responsivo e acessibilidade (acréscimos à §7 da 001)

- 320 px a 1920 px sem rolagem horizontal do documento (tabela larga não existe: abaixo de
  `lg` vira cartões); zoom de 200% sem perda de conteúdo ou ação.
- Uma variante por vez na árvore de acessibilidade; trocar a largura preserva campos, filtros,
  página e diálogo aberto.
- Menu de ações: padrão WAI-ARIA de menu (setas, Home/End, Esc devolve o foco ao botão).
  Diálogo de confirmação: foco inicial no botão de cancelar, Esc cancela, foco volta ao
  gatilho. Avisos: `role="status"` (sucesso) e `role="alert"` (falha).
- Selos não dependem só de cor (texto sempre presente).

## 7. Cenários E2E bloqueantes acrescentados (L5)

Contra a stack real (Playwright + axe), com o apoio de falhas da API (D69) onde indicado.
Todos com escuta de console falhando em violação de CSP.

1. **Criação ponta a ponta** (SC-010): administrador cria conta “Usuário”; em contexto
   anônimo separado, a pessoa entra, cai em `/trocar-senha`, troca e chega a “Meu acesso”
   (SC-018); a conta aparece na lista com senha definitiva e último acesso de hoje.
2. **Ações e sessões**: bloquear (com motivo), desbloquear, trocar perfil, redefinir senha,
   encerrar sessões, desativar e reativar; a aba da conta-alvo vai para nova entrada (ou
   recusa) na próxima operação.
3. **Permissões**: conta “Usuário” não vê “Contas”; `/contas` direto mostra “Sem permissão”.
4. **Própria conta e suporte**: o detalhe da própria conta não oferece ações; o da conta de
   suporte oferece só bloquear, desbloquear e desativar.
5. **Filtros no endereço**: busca, situação, perfil, último acesso, ordem e página; voltar e
   recarregar mantêm a visão; página inválida vira 1.
6. **Falhas simuladas** (FR-076): lista com 503 (“Tentar de novo” recupera), ação com 429
   (aviso com prazo) e ação com 409 (mensagem e detalhe recarregado).
7. **Tema** (SC-014): sistema escuro + conta “Claro”: nenhum quadro autenticado escuro na
   recarga; troca pelo seletor; falha simulada no `PUT /me/theme` volta ao anterior com aviso;
   axe nos dois temas em todas as telas.
8. **Responsivo** (SC-015): “Meu acesso”, “Contas”, detalhe, criação e “Minha conta” em 320 px
   e 1280 px: sem rolagem horizontal, mesmas informações e ações, cada nome acessível
   principal encontrado uma única vez; mudar a largura com filtro e texto digitado preserva o
   estado.
9. **Troca da própria senha**: sucesso mantém a aba e encerra outra sessão da mesma conta;
   senha atual errada mostra o erro no campo.
10. **Regressão** (SC-020): os cenários E2E da L3 e da L4 continuam passando, com o
    preparo de acesso ajustado (perfil `administrador` e troca da provisória).
