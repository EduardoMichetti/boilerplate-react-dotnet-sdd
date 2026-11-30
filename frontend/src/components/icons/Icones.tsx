// Ícones SVG próprios, inline (G38): decorativos (`aria-hidden`), o nome acessível vem do texto
// do link ou botão. Reutilizáveis pelos módulos; sem pacote de ícones.

interface PropriedadesIcone {
    className?: string;
}

function Svg({
    className = 'size-6',
    children,
}: PropriedadesIcone & { children: React.ReactNode }) {
    return (
        <svg
            aria-hidden="true"
            focusable="false"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
            className={className}
        >
            {children}
        </svg>
    );
}

/** "Meu acesso": pessoa com escudo. */
export function IconeMeuAcesso(propriedades: PropriedadesIcone) {
    return (
        <Svg {...propriedades}>
            <circle cx="10" cy="8" r="4" />
            <path d="M3 21v-1a6 6 0 0 1 9-5.2" />
            <path d="M18 13l3 1.2v2.6c0 2-1.3 3.4-3 4.2-1.7-.8-3-2.2-3-4.2v-2.6z" />
        </Svg>
    );
}

/** Menu (três linhas). */
export function IconeMenu(propriedades: PropriedadesIcone) {
    return (
        <Svg {...propriedades}>
            <path d="M4 6h16M4 12h16M4 18h16" />
        </Svg>
    );
}

/** Expandir (setas para a direita). */
export function IconeExpandir(propriedades: PropriedadesIcone) {
    return (
        <Svg {...propriedades}>
            <path d="M6 6l6 6-6 6M13 6l6 6-6 6" />
        </Svg>
    );
}

/** Recolher (setas para a esquerda). */
export function IconeRecolher(propriedades: PropriedadesIcone) {
    return (
        <Svg {...propriedades}>
            <path d="M18 6l-6 6 6 6M11 6l-6 6 6 6" />
        </Svg>
    );
}
