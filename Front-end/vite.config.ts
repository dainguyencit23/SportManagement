import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// The backend has no CORS policy, so the dev server proxies /api to it.
// Run the API with the "http" launch profile (http://localhost:5235), or set VITE_API_TARGET.
const apiTarget = process.env.VITE_API_TARGET ?? 'http://localhost:5235';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: true },
      '/hubs': { target: apiTarget, changeOrigin: true, ws: true },
      // Development-only VNPay mock page served by the API (PaymentGateway:Provider = Mock).
      '/mock-vnpay': { target: apiTarget, changeOrigin: true },
    },
  },
});
