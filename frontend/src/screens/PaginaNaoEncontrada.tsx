import { Link } from 'react-router';
import { TituloTela } from '../components/TituloTela';

/** Página não encontrada (ui.md §1): com sessão, dentro da casca; sem sessão, página simples. */
export function PaginaNaoEncontrada({ comSessao }: { comSessao: boolean }) {
    return (
        <section className="flex flex-col gap-4">
            <TituloTela>Página não encontrada</TituloTela>
            <p>
                {comSessao ? (
                    <Link to="/contexto" className="link">
                        Ir para Meu acesso
                    </Link>
                ) : (
                    <Link to="/entrar" className="link">
                        Ir para a entrada
                    </Link>
                )}
            </p>
        </section>
    );
}
