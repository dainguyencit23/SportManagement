import { Navigate, Route, Routes } from 'react-router-dom';
import PlayerLayout from './components/PlayerLayout';
import HomePage from './pages/player/HomePage';
import SportCenterDetailPage from './pages/player/SportCenterDetailPage';
import FieldDetailPage from './pages/player/FieldDetailPage';
import CenterReviewsPage from './pages/player/CenterReviewsPage';
import FavoritesPage from './pages/player/FavoritesPage';
import NotificationsPage from './pages/player/NotificationsPage';
import ProfilePage from './pages/account/ProfilePage';
import ChangePasswordPage from './pages/account/ChangePasswordPage';
import HoldServicesPage from './pages/booking/HoldServicesPage';
import MyHoldsPage from './pages/booking/MyHoldsPage';
import BookingCreatedPage from './pages/booking/BookingCreatedPage';
import PaymentPage from './pages/booking/PaymentPage';
import PaymentResultPage from './pages/booking/PaymentResultPage';
import MyBookingsPage from './pages/booking/MyBookingsPage';
import BookingDetailPage from './pages/booking/BookingDetailPage';
import EditBookingPage from './pages/booking/EditBookingPage';
import CancelBookingPage from './pages/booking/CancelBookingPage';
import WriteReviewPage from './pages/booking/WriteReviewPage';
import RefundHistoryPage from './pages/booking/RefundHistoryPage';
import TransactionHistoryPage from './pages/booking/TransactionHistoryPage';
import ReplacementOptionsPage from './pages/recovery/ReplacementOptionsPage';
import ConfirmOptionPage from './pages/recovery/ConfirmOptionPage';
import RejectRecoveryPage from './pages/recovery/RejectRecoveryPage';
import SignInPage from './pages/auth/SignInPage';
import SignUpPage from './pages/auth/SignUpPage';
import ForgotPasswordPage from './pages/auth/ForgotPasswordPage';
import AwaitingApprovalPage from './pages/auth/AwaitingApprovalPage';
import OwnerLayout from './components/OwnerLayout';
import OwnerOverviewPage from './pages/owner/OwnerOverviewPage';
import OwnerCentersPage from './pages/owner/OwnerCentersPage';
import OwnerCenterFormPage from './pages/owner/OwnerCenterFormPage';
import OwnerCenterDetailPage from './pages/owner/OwnerCenterDetailPage';
import OwnerFieldsPage from './pages/owner/OwnerFieldsPage';
import OwnerCloseFieldPage from './pages/owner/OwnerCloseFieldPage';
import OwnerBookingsPage from './pages/owner/OwnerBookingsPage';
import OwnerCheckInPage from './pages/owner/OwnerCheckInPage';
import OwnerRefundsPage from './pages/owner/OwnerRefundsPage';
import OwnerReviewsPage from './pages/owner/OwnerReviewsPage';
import OwnerFieldServicesPage from './pages/owner/OwnerFieldServicesPage';
import { AdminLayout } from './components/OwnerLayout';
import AdminUsersPage from './pages/admin/AdminUsersPage';
import AdminUserDetailPage from './pages/admin/AdminUserDetailPage';
import AdminCentersPage from './pages/admin/AdminCentersPage';
import AdminSuspendCenterPage from './pages/admin/AdminSuspendCenterPage';
import AdminServicesPage from './pages/admin/AdminServicesPage';
import AdminBookingsPage from './pages/admin/AdminBookingsPage';
import AdminReviewsPage from './pages/admin/AdminReviewsPage';

export default function App() {
  return (
    <Routes>
      {/* Screens with the Player top bar and bottom tab bar. */}
      <Route element={<PlayerLayout />}>
        <Route index element={<HomePage />} />
        <Route path="favorites" element={<FavoritesPage />} />
        <Route path="bookings" element={<MyBookingsPage />} />
        <Route path="notifications" element={<NotificationsPage />} />
        <Route path="account" element={<ProfilePage />} />
      </Route>

      {/* Screens with their own contextual header. */}
      <Route path="centers/:id" element={<SportCenterDetailPage />} />
      <Route path="centers/:id/reviews" element={<CenterReviewsPage />} />
      <Route path="fields/:id" element={<FieldDetailPage />} />
      <Route path="booking/hold/:holdId" element={<HoldServicesPage />} />
      <Route path="holds" element={<MyHoldsPage />} />
      <Route path="bookings/:id" element={<BookingDetailPage />} />
      <Route path="bookings/:id/created" element={<BookingCreatedPage />} />
      <Route path="bookings/:id/edit" element={<EditBookingPage />} />
      <Route path="bookings/:id/cancel" element={<CancelBookingPage />} />
      <Route path="bookings/:id/review" element={<WriteReviewPage />} />
      <Route path="recoveries/:id" element={<ReplacementOptionsPage />} />
      <Route path="recoveries/:id/options/:optionId" element={<ConfirmOptionPage />} />
      <Route path="recoveries/:id/reject" element={<RejectRecoveryPage />} />
      <Route path="refunds" element={<RefundHistoryPage />} />
      <Route path="transactions" element={<TransactionHistoryPage />} />
      <Route path="bookings/:id/pay" element={<PaymentPage />} />
      <Route path="payment/result" element={<PaymentResultPage />} />
      <Route path="account/change-password" element={<ChangePasswordPage />} />

      {/* Owner Portal: sidebar layout, Owner role only. */}
      <Route path="owner" element={<OwnerLayout />}>
        <Route index element={<OwnerOverviewPage />} />
        <Route path="centers" element={<OwnerCentersPage />} />
        <Route path="centers/new" element={<OwnerCenterFormPage />} />
        <Route path="centers/:id" element={<OwnerCenterDetailPage />} />
        <Route path="centers/:id/edit" element={<OwnerCenterFormPage />} />
        <Route path="fields" element={<OwnerFieldsPage />} />
        <Route path="fields/:id/close" element={<OwnerCloseFieldPage />} />
        <Route path="fields/:id/services" element={<OwnerFieldServicesPage />} />
        <Route path="bookings" element={<OwnerBookingsPage />} />
        <Route path="check-in" element={<OwnerCheckInPage />} />
        <Route path="refunds" element={<OwnerRefundsPage />} />
        <Route path="reviews" element={<OwnerReviewsPage />} />
        <Route path="notifications" element={<NotificationsPage />} />
        <Route path="account" element={<ProfilePage />} />
      </Route>

      {/* Admin Console: same sidebar shell, Admin role only. */}
      <Route path="admin" element={<AdminLayout />}>
        <Route index element={<AdminUsersPage />} />
        <Route path="users/:id" element={<AdminUserDetailPage />} />
        <Route path="centers" element={<AdminCentersPage />} />
        <Route path="centers/:id/suspend" element={<AdminSuspendCenterPage />} />
        <Route path="services" element={<AdminServicesPage />} />
        <Route path="bookings" element={<AdminBookingsPage />} />
        <Route path="reviews" element={<AdminReviewsPage />} />
        <Route path="notifications" element={<NotificationsPage />} />
        <Route path="account" element={<ProfilePage />} />
      </Route>

      {/* Account access screens. */}
      <Route path="sign-in" element={<SignInPage />} />
      <Route path="sign-up" element={<SignUpPage />} />
      <Route path="forgot-password" element={<ForgotPasswordPage />} />
      <Route path="awaiting-approval" element={<AwaitingApprovalPage />} />
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
