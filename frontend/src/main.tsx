import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './app/App';
import './styles/app.css';

const elementoRaiz = document.getElementById('raiz');
if (elementoRaiz === null) {
    throw new Error('Elemento #raiz ausente em index.html.');
}

createRoot(elementoRaiz).render(
    <StrictMode>
        <App />
    </StrictMode>,
);
