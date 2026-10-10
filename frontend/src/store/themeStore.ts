import { create } from 'zustand';

type Theme = 'light' | 'dark';

const THEME_KEY = 'gam3eya.theme';
const LIGHT_THEME_COLOR = '#0E3B34'; // matches index.html's default <meta name="theme-color">
const DARK_THEME_COLOR = '#08211d'; // --color-nile-950, this app's darkest brand tone

function getSystemPreference(): Theme {
  return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
}

function getInitialTheme(): Theme {
  const stored = localStorage.getItem(THEME_KEY);
  return stored === 'light' || stored === 'dark' ? stored : getSystemPreference();
}

/**
 * Toggling the "dark" class on <html> is what src/index.css's
 * `@custom-variant dark` actually keys off of - every dark: utility
 * class in the app is inert until this class is present. Also updates
 * the PWA's theme-color meta tag so the OS status bar/task switcher
 * chrome (see index.html) matches instead of staying teal in dark mode.
 */
function applyTheme(theme: Theme) {
  document.documentElement.classList.toggle('dark', theme === 'dark');

  const meta = document.querySelector('meta[name="theme-color"]');
  meta?.setAttribute('content', theme === 'dark' ? DARK_THEME_COLOR : LIGHT_THEME_COLOR);
}

interface ThemeState {
  theme: Theme;
  setTheme: (theme: Theme) => void;
  toggleTheme: () => void;
}

export const useThemeStore = create<ThemeState>((set, get) => {
  // Applied once at module load (before React even renders) rather than
  // in a useEffect, so the very first paint already matches the stored
  // preference instead of flashing light-then-dark.
  const initialTheme = getInitialTheme();
  applyTheme(initialTheme);

  return {
    theme: initialTheme,
    setTheme: (theme) => {
      localStorage.setItem(THEME_KEY, theme);
      applyTheme(theme);
      set({ theme });
    },
    toggleTheme: () => {
      get().setTheme(get().theme === 'dark' ? 'light' : 'dark');
    },
  };
});
