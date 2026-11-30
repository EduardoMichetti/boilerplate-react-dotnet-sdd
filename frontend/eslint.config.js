import pluginQuery from '@tanstack/eslint-plugin-query';
import reactHooks from 'eslint-plugin-react-hooks';
import { defineConfig } from 'eslint/config';
import tseslint from 'typescript-eslint';

const ARMAZENAMENTO_VEDADO =
    'A interface não grava nada no armazenamento do navegador (NFR-012, D36).';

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
            'no-restricted-syntax': [
                'error',
                {
                    selector: "JSXAttribute[name.name='style']",
                    message:
                        'Prop `style` proibida: a CSP não admite estilo inline (D26). Use classes.',
                },
            ],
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
