import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
    plugins: [react()],
    define: {
        __ID_BUILD__: JSON.stringify('teste'),
    },
    test: {
        environment: 'jsdom',
        // Testes dos scripts (G51) rodam em `node`, declarado no próprio arquivo.
        include: ['src/**/*.test.{ts,tsx}', 'scripts/**/*.test.mjs'],
        setupFiles: ['src/preparacaoTestes.ts'],
        // Fuso fixo também para o processo dos testes (a validade da sessão usa o fuso local).
        env: { TZ: 'America/Sao_Paulo' },
    },
});
