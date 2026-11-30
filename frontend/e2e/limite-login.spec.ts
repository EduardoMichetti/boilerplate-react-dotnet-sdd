import {
    aguardarJanelaVazia,
    expect,
    registrarLoginSemEspera,
    test,
    verificarAxe,
} from './support/fixtures';

/**
 * Limite real de login (T213; ui.md §3): projeto `limite-login`, executado por último porque
 * deixa o IP no limite até o `Retry-After`. Email inexistente: 401 sem contar falhas de nenhuma
 * conta (não bloqueia as contas sintéticas).
 */

const SESSOES = '/api/v1/sessions';

test('seis logins seguidos → 429 com o tempo de Retry-After; botão liberado no prazo sem reenvio', async ({
    page,
    rede,
}) => {
    test.setTimeout(300_000);
    await aguardarJanelaVazia();

    await page.goto('/entrar');
    const email = page.getByLabel('Email');
    const senha = page.getByLabel('Senha');
    const botao = page.getByRole('button', { name: 'Entrar', exact: true });
    const alerta = page.getByRole('alert');

    const tentar = async (): Promise<{ status: number; retryAfter: string | null }> => {
        await email.fill('inexistente@example.invalid');
        await senha.fill('Senha-Errada-123');
        const resposta = page.waitForResponse(
            (r) => r.request().method() === 'POST' && new URL(r.url()).pathname === SESSOES,
        );
        registrarLoginSemEspera();
        await botao.click();
        const recebida = await resposta;
        return { status: recebida.status(), retryAfter: recebida.headers()['retry-after'] ?? null };
    };

    for (let tentativa = 1; tentativa <= 5; tentativa++) {
        const { status } = await tentar();
        expect(status, `tentativa ${String(tentativa)}`).toBe(401);
        await expect(alerta).toHaveText('Email ou senha inválidos.');
    }

    const { status, retryAfter } = await tentar();
    expect(status).toBe(429);
    expect(retryAfter).not.toBeNull();
    const segundos = Number(retryAfter);
    expect(segundos).toBeGreaterThan(0);
    const minutos = Math.ceil(segundos / 60);

    await expect(alerta).toHaveText(
        `Muitas tentativas. Tente novamente em cerca de ${String(minutos)} minuto(s).`,
    );
    await expect(botao).toBeDisabled();
    await verificarAxe(page, 'muitas tentativas');

    // Liberado no prazo, sem reenvio automático.
    const marca = rede.marcar();
    await expect(botao).toBeEnabled({ timeout: segundos * 1000 + 5_000 });
    expect(rede.chamadasApi(marca).filter((chamada) => chamada === `POST ${SESSOES}`)).toEqual([]);
});
