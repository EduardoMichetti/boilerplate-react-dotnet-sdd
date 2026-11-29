import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
    plugins: [react()],
    define: {
        __ID_BUILD__: JSON.stringify('teste'),
    },
    test: {
        environment: 'jsdom',
        include: ['src/**/*.test.{ts,tsx}'],
        setupFiles: ['src/preparacaoTestes.ts'],
        // Fuso fixo também para o processo dos testes (a validade da sessão usa o fuso local).
        env: { TZ: 'America/Sao_Paulo' },
    },
});
