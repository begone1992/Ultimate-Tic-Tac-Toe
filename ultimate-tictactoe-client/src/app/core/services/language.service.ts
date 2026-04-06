import { inject, Injectable, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

export type Language = 'en' | 'mk' | 'tr';

export const LANGUAGES: { code: Language; label: string }[] = [
  { code: 'en', label: 'EN' },
  { code: 'mk', label: 'MK' },
  { code: 'tr', label: 'TR' },
];

const STORAGE_KEY = 'utm-lang';
const DEFAULT_LANG: Language = 'en';

@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly translate = inject(TranslateService);

  readonly available = LANGUAGES;
  readonly current = signal<Language>(this.resolveInitialLang());

  init(): void {
    this.translate.addLangs(LANGUAGES.map(l => l.code));
    this.translate.setDefaultLang(DEFAULT_LANG);
    this.translate.use(this.current());
  }

  setLanguage(lang: Language): void {
    this.current.set(lang);
    this.translate.use(lang);
    try { localStorage.setItem(STORAGE_KEY, lang); } catch { /* private mode */ }
  }

  private resolveInitialLang(): Language {
    try {
      const stored = localStorage.getItem(STORAGE_KEY) as Language | null;
      if (stored && LANGUAGES.some(l => l.code === stored)) return stored;
    } catch { /* private mode */ }

    const browser = navigator.language.slice(0, 2) as Language;
    if (LANGUAGES.some(l => l.code === browser)) return browser;

    return DEFAULT_LANG;
  }
}
