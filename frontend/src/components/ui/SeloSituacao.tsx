/** Tom do selo: só reforça o texto, que sempre diz a situação (WCAG 1.4.1). */
export type TomSelo = 'neutro' | 'sucesso' | 'aviso' | 'perigo' | 'info';

const CLASSES: Record<TomSelo, string> = {
    neutro: 'border-borda bg-superficie-2 text-texto',
    sucesso: 'border-sucesso-borda bg-sucesso-fundo text-sucesso',
    aviso: 'border-aviso-borda bg-aviso-fundo text-aviso',
    perigo: 'border-perigo-borda bg-perigo-fundo text-perigo',
    info: 'border-info-borda bg-info-fundo text-info',
};

/** Selo de situação (D68): texto obrigatório, cor só como reforço. */
export function SeloSituacao({ tom, children }: { tom: TomSelo; children: string }) {
    return (
        <span
            className={`inline-flex items-center rounded border px-2 py-0.5 text-sm font-medium ${CLASSES[tom]}`}
        >
            {children}
        </span>
    );
}
