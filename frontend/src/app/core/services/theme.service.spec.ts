import { describe, expect, it } from 'vitest';
import { ThemeService } from './theme.service';

describe('ThemeService', () => {
  it('toggles between light and dark themes and updates document attribute', () => {
    document.documentElement.removeAttribute('data-theme');
    const service = new ThemeService();

    const initial = service.mode();
    service.toggle();
    const toggled = service.mode();

    expect(toggled).not.toBe(initial);
    expect(document.documentElement.getAttribute('data-theme')).toBe(toggled);
  });
});
