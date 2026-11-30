import { defineConfig, devices } from '@playwright/test';
import { origemConfigurada } from './e2e/support/ambiente';

/**
 * E2E (T211, D30): somente Chromium, contra a API servindo a interface preparada por
 * `infra/scripts/preparar-acesso-local.ps1` (sem `webServer`). Execução serial — a stack, as
 * contas sintéticas e o limite de login são compartilhados — e o projeto `limite-login` por
 * último, porque deixa o IP no limite até o `Retry-After`.
 */
export default defineConfig({
    testDir: 'e2e',
    outputDir: 'test-results',
    fullyParallel: false,
    workers: 1,
    retries: 0,
    forbidOnly: Boolean(process.env.CI),
    // Cada jornada pode esperar a janela local de logins (até ~61 s).
    timeout: 180_000,
    expect: { timeout: 10_000 },
    reporter: [['list'], ['html', { open: 'never', outputFolder: 'playwright-report' }]],
    use: {
        ...(origemConfigurada() === undefined ? {} : { baseURL: origemConfigurada() }),
        locale: 'pt-BR',
        timezoneId: 'America/Sao_Paulo',
        trace: 'retain-on-failure',
        video: 'retain-on-failure',
        screenshot: 'only-on-failure',
    },
    projects: [
        {
            name: 'chromium',
            testIgnore: /limite-login\.spec\.ts/,
            use: { ...devices['Desktop Chrome'], viewport: { width: 1280, height: 800 } },
        },
        {
            name: 'limite-login',
            testMatch: /limite-login\.spec\.ts/,
            dependencies: ['chromium'],
            use: { ...devices['Desktop Chrome'], viewport: { width: 1280, height: 800 } },
        },
    ],
});
