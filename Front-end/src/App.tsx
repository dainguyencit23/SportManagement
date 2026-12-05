import { Navigate, Route, Routes } from 'react-router-dom';
import PlayerLayout from './components/PlayerLayout';
import HomePage from './pages/player/HomePage';
import SportCenterDetailPage from './pages/player/SportCenterDetailPage';
import FieldDetailPage from './pages/player/FieldDetailPage';
import CenterReviewsPage from './pages/player/CenterReviewsPage';
import FavoritesPage from './pages/player/FavoritesPage';
import SignInPage from './pages/SignInPage';
import ComingSoonPage from './pages/ComingSoonPage';

export default function App() {
  return (
    <Routes>
      {/* Screens with the Player top bar and bottom tab bar. */}
      <Route element={<PlayerLayout />}>
        <Route index element={<HomePage />} />
        <Route path="favorites" element={<FavoritesPage />} />
        <Route path="bookings" element={<ComingSoonPage title="My bookings" />} />
        <Route path="notifications" element={<ComingSoonPage title="Notifications" />} />
        <Route path="account" element={<ComingSoonPage title="Account" />} />
      </Route>

      {/* Screens with their own contextual header. */}
      <Route path="centers/:id" element={<SportCenterDetailPage />} />
      <Route path="centers/:id/reviews" element={<CenterReviewsPage />} />
      <Route path="fields/:id" element={<FieldDetailPage />} />
      <Route path="booking/new" element={<ComingSoonPage title="Confirm booking" showBack />} />
      <Route path="sign-in" element={<SignInPage />} />
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
