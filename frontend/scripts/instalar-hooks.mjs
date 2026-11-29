// `prepare` (ADR 0006 §5, T223): instala o hook de pré-commit de `frontend/.husky` no `.git` da
// raiz do repositório. Usa a API do husky pelo node (o `.bin` instalado no container Linux não
// tem atalhos para o Windows). `HUSKY=0` (CI, Dockerfile.api) ou ausência de `.git` acima de
// `frontend/` (container com só `frontend/` montado) não instalam nada e não falham o `npm ci`.
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import husky from 'husky';

const raizRepositorio = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
process.chdir(raizRepositorio);

const mensagem = husky('frontend/.husky');
if (mensagem) {
    console.log(`husky: ${mensagem}`);
}
