import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { BrowserRouter } from 'react-router';
import { ClienteApi } from '../api/ClienteApi';
import { criarClienteConsultas } from '../api/clienteConsultas';
import { ProvedorClienteApi } from '../api/contextoClienteApi';
import { ProvedorSessao } from '../session/ProvedorSessao';
import { Roteador } from './Roteador';

interface PropriedadesAplicacao {
    /** Transporte da aba (testes injetam `fetch` simulado). */
    cliente: ClienteApi;
    /** `QueryClient` único da aba. */
    clienteConsultas: QueryClient;
}

/**
 * Árvore da aplicação sem o roteador do navegador: `QueryClientProvider` por fora do provedor
 * de sessão (ADR 0006 §1, T222), que comanda os estados da aba.
 */
export function Aplicacao({ cliente, clienteConsultas }: PropriedadesAplicacao) {
    return (
        <QueryClientProvider client={clienteConsultas}>
            <ProvedorClienteApi cliente={cliente}>
                <ProvedorSessao>
                    <Roteador />
                </ProvedorSessao>
            </ProvedorClienteApi>
        </QueryClientProvider>
    );
}

/** Aplicação da aba: um `ClienteApi` e um `QueryClient` por aba, sem persistência. */
export function App() {
    const [cliente] = useState(() => new ClienteApi());
    const [clienteConsultas] = useState(criarClienteConsultas);
    return (
        <BrowserRouter>
            <Aplicacao cliente={cliente} clienteConsultas={clienteConsultas} />
        </BrowserRouter>
    );
}
