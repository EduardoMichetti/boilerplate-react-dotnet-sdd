/** Indicador anunciado (`role="status"`) com rótulo acessível. */
export function IndicadorCarregamento({ rotulo = 'Carregando…' }: { rotulo?: string }) {
    return (
        <p role="status" className="flex items-center gap-2 text-texto-suave">
            <svg
                aria-hidden="true"
                focusable="false"
                viewBox="0 0 24 24"
                className="size-5 animate-spin"
            >
                <circle
                    cx="12"
                    cy="12"
                    r="9"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="3"
                    strokeOpacity="0.25"
                />
                <path
                    d="M21 12a9 9 0 0 0-9-9"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="3"
                    strokeLinecap="round"
                />
            </svg>
            {rotulo}
        </p>
    );
}
