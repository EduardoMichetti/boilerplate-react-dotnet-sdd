import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';
import { pluginIdBuild } from './scripts/plugin-id-build.ts';

// Desenvolvimento: `vite dev` encaminha estas rotas à API local, para que o navegador veja uma
// única origem (D22). Padrão = PORTA_API da instalação A no Compose local.
const origemApi = process.env.ORIGEM_API_DESENVOLVIMENTO ?? 'http://localhost:8080';

export default defineConfig({
    plugins: [pluginIdBuild(), react(), tailwindcss()],
    build: {
        manifest: true,
    },
    server: {
        proxy: {
            '/api': origemApi,
            '/openapi': origemApi,
            '/health': origemApi,
        },
    },
});
