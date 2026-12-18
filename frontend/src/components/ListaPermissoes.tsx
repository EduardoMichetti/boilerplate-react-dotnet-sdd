import type { PermissionDetail } from '../api/tipos';

/**
 * Permissões efetivas na ordem de `permissionDetails` (ui.md §2.2): descrição como texto
 * principal e código como secundário. Sem tabela própria de descrições.
 */
export function ListaPermissoes({ detalhes }: { detalhes: readonly PermissionDetail[] }) {
    return (
        <ul className="flex flex-col gap-2">
            {detalhes.map((detalhe) => (
                <li key={detalhe.code}>
                    <span>{detalhe.description}</span>
                    <span className="text-texto-suave">
                        {' — '}
                        <code className="font-mono text-sm">{detalhe.code}</code>
                    </span>
                </li>
            ))}
        </ul>
    );
}
