import pluginQuery from '@tanstack/eslint-plugin-query';
import reactHooks from 'eslint-plugin-react-hooks';
import { defineConfig } from 'eslint/config';
import tseslint from 'typescript-eslint';

const ARMAZENAMENTO_VEDADO =
    'A interface não grava nada no armazenamento do navegador (NFR-012, D36).';

// Regras da L5 (T286). `no-restricted-imports` e `no-restricted-syntax` não se somam entre blocos
// do flat config (o último que casa vence): cada bloco abaixo monta a lista completa.

const BASE_UI =
    'Base UI só por subpath e sem `select` nem `scroll-area` (ADR 0006 §3, D56): use `@base-ui/react/<componente>`.';
const CONTRATO_GERADO =
    'Tipos do contrato só por `src/api/tipos.ts`: `contrato.gen.ts` é gerado (D52).';
const FUNDACAO_SEM_MODULO =
    'A fundação não depende de módulo, exceto em `src/app/composicao.ts` (ADR 0009 §2).';
const BASE_COMPARTILHADA =
    'Base compartilhada (ADR 0009 §2): `ui` e `icons` importam só react, react-dom, @base-ui/react/* e a própria base.';

/**
 * Importações vetadas em `src/`.
 * @param {{ contratoGerado?: boolean, modulos?: boolean, base?: boolean }} opcoes
 */
function importacoesVetadas({ contratoGerado = true, modulos = true, base = false } = {}) {
    const patterns = [
        {
            group: [
                '@base-ui/react/select',
                '@base-ui/react/select/*',
                '@base-ui/react/scroll-area',
                '@base-ui/react/scroll-area/*',
            ],
            message: BASE_UI,
        },
    ];
    if (contratoGerado) {
        patterns.push({ regex: '(^|/)contrato\\.gen(\\.ts)?$', message: CONTRATO_GERADO });
    }
    if (modulos) {
        patterns.push({ regex: '^@modules/|(^|/)modules(/|$)', message: FUNDACAO_SEM_MODULO });
    }
    if (base) {
        patterns.push(
            { regex: '^@/(api|session|app|screens)(/|$)', message: BASE_COMPARTILHADA },
            { regex: '^@modules/', message: BASE_COMPARTILHADA },
            // Relativa que sai de src/components/<ui|icons> para fora da base.
            { regex: '^\\.\\./(\\.\\.(/|$)|(?!(ui|icons)(/|$)))', message: BASE_COMPARTILHADA },
        );
    }
    return ['error', { paths: [{ name: '@base-ui/react', message: BASE_UI }], patterns }];
}

/** Classe de cor fixa do Tailwind (paleta, `white`, `black`) com prefixo de cor. */
const PREFIXOS_COR =
    '(bg|text|border|ring|outline|fill|stroke|divide|from|via|to|decoration|accent|caret|shadow)';
const PALETA =
    '(slate|gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose)';
const COR_FIXA = new RegExp(
    `\\b${PREFIXOS_COR}-${PALETA}-[0-9]|\\b${PREFIXOS_COR}-(white|black)\\b`,
).source;

const SINTAXE = {
    estiloInline: {
        selector: "JSXAttribute[name.name='style']",
        message: 'Prop `style` proibida: a CSP não admite estilo inline (D26). Use classes.',
    },
    zodNomeado: {
        selector:
            "ImportDeclaration[source.value='zod'] > :matches(ImportSpecifier, ImportDefaultSpecifier)",
        message: "Zod só como `import * as z from 'zod'` (D55).",
    },
    chaveLiteral: {
        selector: "Property[key.name='queryKey'] > ArrayExpression",
        message:
            'Chave de consulta literal só na fábrica de `src/api/consultas*.ts` (ADR 0006 §1, D53).',
    },
    corFixaLiteral: {
        selector: `Literal[value=/${COR_FIXA}/]`,
        message: 'Cor fixa do Tailwind: use os tokens de tema (`bg-fundo`, `text-texto`…), D67.',
    },
    corFixaTemplate: {
        selector: `TemplateElement[value.raw=/${COR_FIXA}/]`,
        message: 'Cor fixa do Tailwind: use os tokens de tema (`bg-fundo`, `text-texto`…), D67.',
    },
};

/** @param {(keyof typeof SINTAXE)[]} nomes */
function sintaxeVetada(nomes) {
    return ['error', ...nomes.map((nome) => SINTAXE[nome])];
}

const TELAS_KIT_E_CASCA = [
    'src/screens/**/*.{ts,tsx}',
    'src/components/**/*.{ts,tsx}',
    'src/app/**/*.{ts,tsx}',
];
const BASE = ['src/components/ui/**/*.{ts,tsx}', 'src/components/icons/**/*.{ts,tsx}'];
const TESTES = ['**/*.test.{ts,tsx}'];

export default defineConfig(
    { ignores: ['dist/', 'test-results/', 'playwright-report/'] },
    tseslint.configs.strictTypeChecked,
    tseslint.configs.stylisticTypeChecked,
    {
        languageOptions: {
            parserOptions: {
                projectService: { allowDefaultProject: ['eslint.config.js', 'scripts/*.mjs'] },
                tsconfigRootDir: import.meta.dirname,
            },
        },
    },
    reactHooks.configs.flat.recommended,
    pluginQuery.configs['flat/recommended'],
    {
        rules: {
            'no-restricted-syntax': sintaxeVetada(['estiloInline', 'zodNomeado']),
            'no-restricted-globals': [
                'error',
                { name: 'localStorage', message: ARMAZENAMENTO_VEDADO },
                { name: 'sessionStorage', message: ARMAZENAMENTO_VEDADO },
                { name: 'indexedDB', message: ARMAZENAMENTO_VEDADO },
            ],
            'no-restricted-properties': [
                'error',
                ...['window', 'globalThis', 'self'].flatMap((objeto) =>
                    ['localStorage', 'sessionStorage', 'indexedDB'].map((propriedade) => ({
                        object: objeto,
                        property: propriedade,
                        message: ARMAZENAMENTO_VEDADO,
                    })),
                ),
            ],
        },
    },
    {
        // Fundação: chave de consulta só pela fábrica; tipos do contrato só por tipos.ts; sem módulo.
        files: ['src/**/*.{ts,tsx}'],
        rules: {
            'no-restricted-imports': importacoesVetadas(),
            'no-restricted-syntax': sintaxeVetada(['estiloInline', 'zodNomeado', 'chaveLiteral']),
        },
    },
    {
        // Telas, kit e casca: só tokens de cor (D67).
        files: TELAS_KIT_E_CASCA,
        rules: {
            'no-restricted-syntax': sintaxeVetada([
                'estiloInline',
                'zodNomeado',
                'chaveLiteral',
                'corFixaLiteral',
                'corFixaTemplate',
            ]),
        },
    },
    {
        // Fábricas de chave de consulta (D53).
        files: ['src/api/consultas*.ts'],
        rules: {
            'no-restricted-syntax': sintaxeVetada(['estiloInline', 'zodNomeado']),
        },
    },
    {
        // Base compartilhada (ADR 0009 §2); os testes dela importam vitest e o preparo dos testes.
        files: BASE,
        ignores: TESTES,
        rules: {
            'no-restricted-imports': importacoesVetadas({ modulos: false, base: true }),
        },
    },
    {
        // Único consumidor de contrato.gen.ts (D52).
        files: ['src/api/tipos.ts'],
        rules: {
            'no-restricted-imports': importacoesVetadas({ contratoGerado: false }),
        },
    },
    {
        // Ponto de composição dos módulos no frontend (ADR 0007 §4, ADR 0009 §2).
        files: ['src/app/composicao.ts'],
        rules: {
            'no-restricted-imports': importacoesVetadas({ modulos: false }),
        },
    },
    {
        // E2E: as guardas leem o armazenamento do navegador para provar que está vazio (NFR-012).
        files: ['e2e/**/*.ts'],
        rules: {
            'no-restricted-globals': 'off',
            'no-restricted-properties': 'off',
        },
    },
    {
        files: ['**/*.js'],
        extends: [tseslint.configs.disableTypeChecked],
    },
);
