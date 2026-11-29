import { createContext, use, type ReactNode } from 'react';
import type { ClienteApi } from './ClienteApi';

const ContextoClienteApi = createContext<ClienteApi | null>(null);

/** Disponibiliza o `ClienteApi` da aba para o provedor de sessão e as consultas. */
export function ProvedorClienteApi({
    cliente,
    children,
}: {
    cliente: ClienteApi;
    children: ReactNode;
}) {
    return <ContextoClienteApi value={cliente}>{children}</ContextoClienteApi>;
}

/** `ClienteApi` da aba. */
export function useClienteApi(): ClienteApi {
    const cliente = use(ContextoClienteApi);
    if (cliente === null) {
        throw new Error('ProvedorClienteApi ausente.');
    }
    return cliente;
}
