import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter } from 'react-router-dom';
import { Toaster } from 'react-hot-toast';
import App from './App.tsx';
import { registerPwa } from './pwa.tsx';
import { ErrorBoundary } from './components/ui/ErrorBoundary';
import { registerGlobalErrorHandlers } from './lib/errorReporting';
import { initMonitoring } from './lib/monitoring';
import './index.css';

initMonitoring();
registerPwa();
registerGlobalErrorHandlers();

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      refetchOnWindowFocus: false,
      staleTime: 15_000,
    },
  },
});

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ErrorBoundary scope="app">
      <QueryClientProvider client={queryClient}>
        <BrowserRouter>
          <App />
          <Toaster
            position="top-left"
            toastOptions={{
              duration: 3500,
              style: {
                fontFamily: 'IBM Plex Sans Arabic, sans-serif',
                direction: 'rtl',
                borderRadius: '12px',
                fontSize: '13.5px',
              },
              success: { iconTheme: { primary: '#2f8f5b', secondary: '#fff' } },
              error: { iconTheme: { primary: '#c1443a', secondary: '#fff' } },
            }}
          />
        </BrowserRouter>
      </QueryClientProvider>
    </ErrorBoundary>
  </StrictMode>,
);
