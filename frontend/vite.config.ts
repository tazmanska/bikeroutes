import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// W trybie dev frontend działa na porcie 5173, a zapytania /api są proxowane
// do backendu .NET (http://localhost:8200).
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:8200'
    }
  }
});
