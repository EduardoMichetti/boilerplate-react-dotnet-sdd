import { TituloTela } from '../components/TituloTela';

/** Empresa indisponível (409 `TENANT_UNAVAILABLE`): casca sem navegação, só Sair. */
export function TelaEmpresaIndisponivel() {
    return (
        <section className="flex flex-col gap-4">
            <TituloTela>Empresa indisponível</TituloTela>
            <p role="status">Empresa indisponível no momento.</p>
        </section>
    );
}
