/** Classe base do kit seguida das classes extras de quem usa o componente. */
export function juntarClasses(base: string, extras: string | undefined): string {
    return extras === undefined || extras === '' ? base : `${base} ${extras}`;
}
