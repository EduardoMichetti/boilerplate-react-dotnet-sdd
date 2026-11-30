import { useState } from 'react';

const FORMATO_HORA = new Intl.DateTimeFormat('pt-BR', { hour: '2-digit', minute: '2-digit' });
const FORMATO_DIA_MES = new Intl.DateTimeFormat('pt-BR', { day: '2-digit', month: '2-digit' });
const FORMATO_DATA = new Intl.DateTimeFormat('pt-BR', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
});

/**
 * Texto estático da validade (ui.md §2.2), no fuso do navegador: teto absoluto
 * (`sessionExpiresAt`) e regra de inatividade (`sessionIdleTimeoutMinutes`). Inclui a data
 * quando o teto não é no dia local corrente.
 */
export function textoValidadeSessao(
    expiraEm: string,
    inatividadeMinutos: number,
    agora: Date,
): string {
    const teto = new Date(expiraEm);
    const hora = FORMATO_HORA.format(teto);
    const quando =
        FORMATO_DATA.format(teto) === FORMATO_DATA.format(agora)
            ? hora
            : `${FORMATO_DIA_MES.format(teto)} às ${hora}`;
    return `Sessão válida até ${quando}, ou após ${String(inatividadeMinutos)} min sem uso.`;
}

/** Validade da sessão, sem contagem regressiva nem aviso prévio de expiração. */
export function ValidadeSessao({
    expiraEm,
    inatividadeMinutos,
}: {
    expiraEm: string;
    inatividadeMinutos: number;
}) {
    const [agora] = useState(() => new Date());
    return <p>{textoValidadeSessao(expiraEm, inatividadeMinutos, agora)}</p>;
}
