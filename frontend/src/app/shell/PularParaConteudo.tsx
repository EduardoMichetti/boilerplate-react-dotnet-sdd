/** Primeiro elemento focável da página (WCAG 2.4.1): leva o foco ao `<main>`. */
export function PularParaConteudo() {
    return (
        <a
            href="#conteudo"
            className="sr-only rounded bg-superficie px-4 py-2 font-medium text-link focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-50"
            onClick={(evento) => {
                evento.preventDefault();
                document.getElementById('conteudo')?.focus();
            }}
        >
            Pular para o conteúdo
        </a>
    );
}
