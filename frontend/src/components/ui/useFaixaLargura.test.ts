import { act, renderHook } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { definirLarguraJanela } from '../../preparacaoTestes';
import { useFaixaLargura } from './useFaixaLargura';

describe('useFaixaLargura (D68)', () => {
    it.each([
        [320, 'estreita'],
        [767, 'estreita'],
        [768, 'media'],
        [1023, 'media'],
        [1024, 'larga'],
        [1280, 'larga'],
    ] as const)('largura %i px é a faixa %s', (largura, faixa) => {
        // Arrange
        definirLarguraJanela(largura);

        // Act
        const { result } = renderHook(() => useFaixaLargura());

        // Assert
        expect(result.current).toBe(faixa);
    });

    it('mudança de largura dispara nova renderização com a faixa nova', () => {
        // Arrange
        definirLarguraJanela(1280);
        const { result } = renderHook(() => useFaixaLargura());

        // Act
        act(() => {
            definirLarguraJanela(800);
        });
        const media = result.current;
        act(() => {
            definirLarguraJanela(320);
        });

        // Assert
        expect(media).toBe('media');
        expect(result.current).toBe('estreita');
    });
});
