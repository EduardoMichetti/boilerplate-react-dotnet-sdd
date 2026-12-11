---
applyTo: "frontend/src/**/*.ts,frontend/src/**/*.tsx"
---

# Revisão de React e TypeScript

- Tipagem estrita: sem `any`, sem asserção insegura, sem cast cego de string para union (validar contra a
  lista de literais).
- Sem números mágicos: limites, paginação, atrasos e timeouts em constantes nomeadas.
- HTTP só pelo `ClienteApi`; dados do servidor só por TanStack Query (`useQuery`/`useMutation`), sem
  `useState`/`useEffect` para buscar dados e sem store como cache de servidor.
- Chaves de consulta por fábrica do módulo, começando pelo id do dono (`['foundation', ...]`); mutação invalida
  só o prefixo da coleção afetada, nunca a raiz do módulo.
- Lógica de dados em hooks e serviços, não em componentes de apresentação; sem arquitetura de estado paralela.
- Efeitos com dependências completas e cleanup de timers, listeners e requisições abortáveis.
- Erro de consulta nunca vira lista vazia nem dado de fallback; "Tentar novamente" ligado à consulta que falhou.
- Preservar status, `code`, `title` e `traceId` do Problem Details ao embrulhar erros; mensagem genérica só
  quando a API não mandar uma. Código de erro lido do payload, nunca deduzido do texto.
- Relançar cancelamento (`AbortError`) em todo tratador de erro.
- Timeout, perda de resposta ou 502/503/504 em operação não idempotente é resultado incerto: não tratar como
  falha definitiva nem repetir a gravação; reconciliar por leitura.
- Trava de operação em andamento definida antes do primeiro `await`, liberada em `finally`.
- Diálogo com mutação em andamento bloqueia todos os caminhos de fechamento (botão, backdrop, Esc); modal
  mantido montado limpa o estado ao fechar.
- Troca de entidade ou rota reseta o estado do recurso e descarta respostas atrasadas.
- Parâmetros de URL validados e normalizados antes de habilitar consultas; `enabled` usa a mesma
  normalização do construtor da requisição.
- Ação condicionada a dado opcional ou não confiável exige o valor permitido explícito (fail-closed).
- Nunca `dangerouslySetInnerHTML` sem sanitizador aprovado; nunca segredo no frontend.
- Restrições do boilerplate: sem prop `style` (CSP), sem `localStorage`/`sessionStorage`/IndexedDB, sem
  biblioteca que injete `<style>`; componente composto só da biblioteca escolhida pela ADR 0006 §3.
- Nomes em Português Técnico; pastas em inglês da lista fechada (`npm run verificar:pastas`).
