// T226 (G40, Constituição IX): toda pasta física sob src/, e2e/ e scripts/ pertence a uma lista
// fechada de nomes em inglês; pasta nova exige acrescentar o nome à lista na revisão. Exceções:
// node_modules e dist (com seu conteúdo) e as pastas nomeadas pelo id do módulo de negócio — os
// filhos diretos de src/modules/ (<id-modulo>), cujo nome não é traduzido; as subpastas dentro
// delas seguem a lista. Sem dependências: só módulos nativos do Node.
import { existsSync, readdirSync } from 'node:fs';
import { join, relative, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const RAIZ_FRONTEND = fileURLToPath(new URL('..', import.meta.url));
const RAIZES_VERIFICADAS = ['src', 'e2e', 'scripts'];
const PASTAS_IGNORADAS = new Set(['node_modules', 'dist']);
const PASTA_MODULOS = join('src', 'modules');

const NOMES_PERMITIDOS = new Set([
    'accounts',
    'api',
    'app',
    'components',
    'icons',
    'modules',
    'screens',
    'session',
    'settings',
    'shell',
    'support',
    'styles',
    'ui',
    'update',
]);

/** @param {string} diretorio @param {string[]} violacoes */
function verificar(diretorio, violacoes) {
    const filhosNomeadosPeloModulo = relative(RAIZ_FRONTEND, diretorio) === PASTA_MODULOS;
    const entradas = readdirSync(diretorio, { withFileTypes: true })
        .filter((entrada) => entrada.isDirectory())
        .map((entrada) => entrada.name)
        .sort();

    for (const nome of entradas) {
        if (PASTAS_IGNORADAS.has(nome)) {
            continue;
        }

        const caminho = join(diretorio, nome);
        if (!filhosNomeadosPeloModulo && !NOMES_PERMITIDOS.has(nome)) {
            violacoes.push(relative(RAIZ_FRONTEND, caminho).split(sep).join('/'));
        }

        verificar(caminho, violacoes);
    }
}

/** @type {string[]} */
const violacoes = [];
for (const raiz of RAIZES_VERIFICADAS) {
    const caminho = join(RAIZ_FRONTEND, raiz);
    if (existsSync(caminho)) {
        verificar(caminho, violacoes);
    }
}

if (violacoes.length > 0) {
    console.error(
        'Pastas fora da lista fechada de nomes em inglês (Constituição IX, G40/T226); renomeie ou, ' +
            'se o nome em inglês for novo, acrescente-o a NOMES_PERMITIDOS em ' +
            'scripts/verificar-nomes-pastas.mjs na revisão:',
    );
    for (const violacao of violacoes) {
        console.error(`  ${violacao}`);
    }
    process.exit(1);
}

console.log('verificar:pastas: todas as pastas de src/, e2e/ e scripts/ estão na lista fechada.');
