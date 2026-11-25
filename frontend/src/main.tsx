import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import './estilos.css';

const elementoRaiz = document.getElementById('raiz');
if (elementoRaiz === null) {
  throw new Error('Elemento #raiz ausente em index.html.');
}

createRoot(elementoRaiz).render(
  <StrictMode>
    <main className="p-4">
      <h1 className="text-xl font-semibold">Acesso</h1>
    </main>
  </StrictMode>,
);
