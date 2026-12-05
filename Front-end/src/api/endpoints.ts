import { api } from './client';
import type {
  RecoveryOptions,
  RecoveryResult,
  BookingResponse,
  CancellationEligibility,
  RefundDetail,
  TransactionRow,
  AvailableSlot,
  BookingDetail,
  CreatePaymentResponse,
  HoldSlotResponse,
  PaymentResponse,
  ServiceResponse,
  VnPayReturnResponse,
  FavoriteResponse,
  FieldAvailability,
  FieldResponse,
  LoginResponse,
  NotificationList,
  PagedResult,
  Province,
  Ward,
  RatingSummary,
  RegisterResponse,
  RegisterRole,
  ReviewResponse,
  SportCenterResponse,
  UserResponse,
  FieldClosureResult,
  OwnerBookingRow,
  OwnerRefundRow,
} from './types';

export const authApi = {
  login: (email: string, password: string) => api<LoginResponse>('POST', '/api/auth/login', { body: { email, password } }),
  register: (body: { name: string; email: string; phoneNumber?: string; password: string; confirmPassword: string; role: RegisterRole }) =>
    api<RegisterResponse>('POST', '/api/auth/register', { body }),
  logout: (refreshToken: string) => api<void>('POST', '/api/auth/logout', { body: { refreshToken } }),
  forgotPassword: (email: string) => api<{ message: string }>('POST', '/api/auth/forgot-password', { body: { email } }),
  verifyPasscode: (email: string, passcode: string) => api<{ resetToken: string }>('POST', '/api/auth/verify-passcode', { body: { email, passcode } }),
  resetPassword: (resetToken: string, newPassword: string) => api<void>('POST', '/api/auth/reset-password', { body: { resetToken, newPassword } }),
  changePassword: (currentPassword: string, newPassword: string, confirmNewPassword: string) =>
    api<void>('POST', '/api/auth/change-password', { body: { currentPassword, newPassword, confirmNewPassword } }),
};

export const usersApi = {
  me: (signal?: AbortSignal) => api<UserResponse>('GET', '/api/users/me', { signal }),
  updateMe: (body: { name: string; phoneNumber?: string | null; avatarUrl?: string | null }) => api<UserResponse>('PUT', '/api/users/me', { body }),
  emailAvailable: (email: string, signal?: AbortSignal) => api<{ available: boolean }>('GET', '/api/users/email-available', { query: { email }, signal }),
  phoneAvailable: (phone: string, signal?: AbortSignal) => api<{ available: boolean }>('GET', '/api/users/phone-available', { query: { phone }, signal }),
};

export const notificationsApi = {
  list: (pageNumber: number, pageSize = 20, signal?: AbortSignal) =>
    api<NotificationList>('GET', '/api/notifications', { query: { pageNumber, pageSize }, signal }),
  unreadCount: (signal?: AbortSignal) => api<{ count: number }>('GET', '/api/notifications/unread-count', { signal }),
  markRead: (id: string) => api<void>('POST', `/api/notifications/${id}/read`),
  markAllRead: () => api<{ marked: number }>('POST', '/api/notifications/read-all'),
};

export const sportCentersApi = {
  search: (keyword: string, pageNumber: number, pageSize = 10, signal?: AbortSignal) =>
    api<PagedResult<SportCenterResponse>>('GET', '/api/sport-centers', { query: { keyword, pageNumber, pageSize }, signal }),
  get: (id: string, signal?: AbortSignal) => api<SportCenterResponse>('GET', `/api/sport-centers/${id}`, { signal }),
  availability: (id: string, date: string, signal?: AbortSignal) =>
    api<FieldAvailability[]>('GET', `/api/sport-centers/${id}/availability`, { query: { date }, signal }),
};

export const fieldsApi = {
  byCenter: (sportCenterId: string, signal?: AbortSignal) =>
    api<PagedResult<FieldResponse>>('GET', '/api/fields', { query: { sportCenterId, pageSize: 50 }, signal }),
  get: (id: string, signal?: AbortSignal) => api<FieldResponse>('GET', `/api/fields/${id}`, { signal }),
  availability: (id: string, date: string, signal?: AbortSignal) =>
    api<FieldAvailability>('GET', `/api/fields/${id}/availability`, { query: { date }, signal }),
};

export const reviewsApi = {
  search: (params: { sportCenterId?: string; rating?: number; keyword?: string; pageNumber?: number; pageSize?: number }, signal?: AbortSignal) =>
    api<PagedResult<ReviewResponse>>('GET', '/api/reviews', { query: params, signal }),
  summary: (sportCenterId: string, signal?: AbortSignal) => api<RatingSummary>('GET', `/api/reviews/summary/${sportCenterId}`, { signal }),
  create: (bookingId: string, rating: number, comment: string) => api<ReviewResponse>('POST', '/api/reviews', { body: { bookingId, rating, comment } }),
  update: (id: string, rating: number, comment: string) => api<ReviewResponse>('PUT', `/api/reviews/${id}`, { body: { rating, comment } }),
  remove: (id: string) => api<void>('DELETE', `/api/reviews/${id}`),
};

export const favoritesApi = {
  mine: (signal?: AbortSignal) => api<FavoriteResponse[]>('GET', '/api/favorites', { signal }),
  add: (sportCenterId: string) => api<FavoriteResponse>('POST', `/api/favorites/${sportCenterId}`),
  remove: (favoriteId: string) => api<void>('DELETE', `/api/favorites/${favoriteId}`),
};

export const timeSlotsApi = {
  all: (signal?: AbortSignal) => api<AvailableSlot[]>('GET', '/api/time-slots', { signal }),
};

export const servicesApi = {
  /** Active services the field offers; only these can be added when booking it. */
  forField: (fieldId: string, signal?: AbortSignal) => api<ServiceResponse[]>('GET', `/api/fields/${fieldId}/services`, { signal }),
};

export type ServiceInput = { serviceName: string; price: number; type?: string | null; description?: string | null; fieldIds?: string[] };

/** Owner: services belong to one of the owner's centers and are offered on the fields they are linked to. */
export const ownerServicesApi = {
  mine: (sportCenterId: string, signal?: AbortSignal) => api<ServiceResponse[]>('GET', '/api/services/mine', { query: { sportCenterId }, signal }),
  create: (body: ServiceInput & { sportCenterId: string }) => api<ServiceResponse>('POST', '/api/services', { body }),
  /** `fieldIds` replaces the fields that offer the service; leave it out to keep them. */
  update: (id: string, body: ServiceInput) => api<ServiceResponse>('PUT', `/api/services/${id}`, { body }),
  activate: (id: string) => api<void>('POST', `/api/services/${id}/activate`),
  deactivate: (id: string) => api<void>('POST', `/api/services/${id}/deactivate`),
  remove: (id: string) => api<{ result: 'Deleted' | 'Deactivated' }>('DELETE', `/api/services/${id}`),
  /** Replaces the services a field offers. */
  setForField: (fieldId: string, serviceIds: string[]) => api<ServiceResponse[]>('PUT', `/api/fields/${fieldId}/services`, { body: { serviceIds } }),
};

export const holdSlotsApi = {
  create: (fieldId: string, bookingDate: string, timeSlotIds: string[]) =>
    api<HoldSlotResponse>('POST', '/api/hold-slots', { body: { fieldId, bookingDate, timeSlotIds } }),
  mine: (signal?: AbortSignal) => api<HoldSlotResponse[]>('GET', '/api/hold-slots/mine', { signal }),
  release: (id: string) => api<void>('DELETE', `/api/hold-slots/${id}`),
};

export const bookingsApi = {
  /** `serviceIds` repeats an id once per unit (2× water = the water id twice). */
  create: (body: { fieldId: string; bookingDate: string; timeSlotIds: string[]; serviceIds: string[] }) =>
    api<BookingDetail>('POST', '/api/bookings', { body }),
  get: (id: string, signal?: AbortSignal) => api<BookingDetail>('GET', `/api/bookings/${id}`, { signal }),
  /** Newest first. The API caps pageSize at 50. */
  mine: (pageNumber: number, pageSize = 50, signal?: AbortSignal) =>
    api<PagedResult<BookingResponse>>('GET', '/api/bookings/mine', { query: { pageNumber, pageSize }, signal }),
  update: (id: string, body: { fieldId?: string; bookingDate?: string; timeSlotIds?: string[] }) => api<BookingDetail>('PUT', `/api/bookings/${id}`, { body }),
  cancellationEligibility: (id: string, signal?: AbortSignal) =>
    api<CancellationEligibility>('GET', `/api/bookings/${id}/cancellation-eligibility`, { signal }),
  cancel: (id: string, reason: string) => api<BookingDetail>('POST', `/api/bookings/${id}/cancel`, { body: { reason } }),
};

export const refundsApi = {
  mine: (pageNumber: number, pageSize = 10, signal?: AbortSignal) =>
    api<PagedResult<RefundDetail>>('GET', '/api/refunds/mine', { query: { pageNumber, pageSize }, signal }),
  byBooking: (bookingId: string, signal?: AbortSignal) => api<RefundDetail[]>('GET', `/api/refunds/by-booking/${bookingId}`, { signal }),
};

export const paymentsApi = {
  /** The server takes the amount from the booking; `amount` is sent only because the DTO has the field. */
  create: (bookingId: string, amount: number, paymentMethod: number) =>
    api<CreatePaymentResponse>('POST', '/api/payments', { body: { bookingId, amount, paymentMethod } }),
  get: (id: string, signal?: AbortSignal) => api<PaymentResponse>('GET', `/api/payments/${id}`, { signal }),
  history: (pageNumber: number, pageSize = 10, signal?: AbortSignal) =>
    api<PagedResult<TransactionRow>>('GET', '/api/payments/history', { query: { pageNumber, pageSize }, signal }),
  /** Verifies the signed VNPay return parameters (display only; the IPN changes the payment state). */
  verifyReturn: (queryString: string, signal?: AbortSignal) => api<VnPayReturnResponse>('GET', `/api/payments/vnpay/return${queryString}`, { signal }),
};

export const recoveriesApi = {
  options: (id: string, filters: { maxPrice?: number; preferredSportCenterId?: string; maxResults?: number }, signal?: AbortSignal) =>
    api<RecoveryOptions>('GET', `/api/recoveries/${id}/options`, { query: filters, signal }),
  accept: (id: string, selectedOptionId: string) => api<RecoveryResult>('POST', `/api/recoveries/${id}/accept`, { body: { selectedOptionId } }),
  reject: (id: string, reason?: string) => api<RecoveryResult>('POST', `/api/recoveries/${id}/reject`, { body: reason ? { reason } : {} }),
};

/* ---------- Owner portal (role Owner) ---------- */

/** Body of POST/PUT /api/sport-centers. The province is derived by the server from wardCode. */
export interface CenterInput {
  centerName: string;
  address: string;
  wardCode: string;
  description?: string | null;
}

/** Read-only Vietnamese provinces and wards (public). */
export const adminUnitsApi = {
  provinces: (signal?: AbortSignal) => api<Province[]>('GET', '/api/provinces', { signal }),
  wards: (provinceCode: string, signal?: AbortSignal) => api<Ward[]>('GET', `/api/provinces/${provinceCode}/wards`, { signal }),
};

export const ownerCentersApi = {
  mine: (signal?: AbortSignal) => api<SportCenterResponse[]>('GET', '/api/sport-centers/mine', { signal }),
  get: (id: string, signal?: AbortSignal) => api<SportCenterResponse>('GET', `/api/sport-centers/mine/${id}`, { signal }),
  create: (body: CenterInput) => api<SportCenterResponse>('POST', '/api/sport-centers', { body }),
  update: (id: string, body: CenterInput) => api<SportCenterResponse>('PUT', `/api/sport-centers/${id}`, { body }),
  remove: (id: string) => api<void>('DELETE', `/api/sport-centers/${id}`),
  addImage: (id: string, imageUrl: string) => api<void>('POST', `/api/sport-centers/${id}/images`, { body: { imageUrl } }),
  removeImage: (id: string, imageId: string) => api<void>('DELETE', `/api/sport-centers/${id}/images/${imageId}`),
};

export const ownerFieldsApi = {
  mine: (sportCenterId: string, signal?: AbortSignal) => api<FieldResponse[]>('GET', '/api/fields/mine', { query: { sportCenterId }, signal }),
  get: (id: string, signal?: AbortSignal) => api<FieldResponse>('GET', `/api/fields/mine/${id}`, { signal }),
  create: (body: { sportCenterId: string; fieldName: string; fieldType: string; pricePerSlot: number }) => api<FieldResponse>('POST', '/api/fields', { body }),
  update: (id: string, body: { fieldName: string; fieldType: string; pricePerSlot: number }) => api<FieldResponse>('PUT', `/api/fields/${id}`, { body }),
  /** Soft delete: the API sets the field to Inactive. */
  remove: (id: string) => api<void>('DELETE', `/api/fields/${id}`),
  close: (id: string, reason: string) => api<FieldClosureResult>('POST', `/api/fields/${id}/close`, { body: { reason } }),
  reactivate: (id: string) => api<void>('POST', `/api/fields/${id}/reactivate`),
};

export const ownerBookingsApi = {
  list: (filters: { sportCenterId?: string; fieldId?: string; date?: string; status?: number; pageNumber?: number; pageSize?: number }, signal?: AbortSignal) =>
    api<PagedResult<OwnerBookingRow>>('GET', '/api/bookings/owner', { query: filters, signal }),
  byCode: (code: string, signal?: AbortSignal) => api<OwnerBookingRow>('GET', `/api/bookings/owner/by-code/${encodeURIComponent(code)}`, { signal }),
  confirm: (id: string) => api<BookingDetail>('POST', `/api/bookings/${id}/confirm`),
  reject: (id: string, reason: string) => api<BookingDetail>('POST', `/api/bookings/${id}/reject`, { body: { reason } }),
  /** Verifies the code; the API does not store a check-in time yet. */
  checkIn: (id: string, checkInCode: string) => api<BookingResponse>('POST', `/api/bookings/${id}/check-in`, { body: { checkInCode } }),
  complete: (id: string) => api<BookingDetail>('POST', `/api/bookings/${id}/complete`),
  noShow: (id: string) => api<BookingDetail>('POST', `/api/bookings/${id}/no-show`),
  cancel: (id: string, reason: string) => api<BookingDetail>('POST', `/api/bookings/${id}/owner-cancel`, { body: { reason } }),
  createRecovery: (bookingId: string, reason: string, description?: string) =>
    api<RecoveryOptions>('POST', '/api/recoveries', { body: { bookingId, reason, description: description || null } }),
};

export const ownerRefundsApi = {
  pending: (pageNumber: number, pageSize = 20, signal?: AbortSignal) =>
    api<PagedResult<OwnerRefundRow>>('GET', '/api/refunds/pending', { query: { pageNumber, pageSize }, signal }),
  failed: (pageNumber: number, pageSize = 20, signal?: AbortSignal) =>
    api<PagedResult<OwnerRefundRow>>('GET', '/api/refunds/failed', { query: { pageNumber, pageSize }, signal }),
  approve: (id: string) => api<RefundDetail>('POST', `/api/refunds/${id}/approve`),
  reject: (id: string, reason: string) => api<RefundDetail>('POST', `/api/refunds/${id}/reject`, { body: { reason } }),
  retry: (id: string) => api<RefundDetail>('POST', `/api/refunds/${id}/retry`),
};

export const ownerReviewsApi = {
  list: (params: { sportCenterId: string; rating?: number; keyword?: string; pageNumber?: number; pageSize?: number }, signal?: AbortSignal) =>
    api<PagedResult<ReviewResponse>>('GET', '/api/reviews/owner', { query: params, signal }),
};

// Admin portal. Status filters are sent as enum names (the API binds them by name).
export type UserStatusName = 'Active' | 'Inactive' | 'Suspended' | 'Deleted' | 'Pending' | 'Rejected';

export const adminUsersApi = {
  search: (filters: { keyword?: string; status?: UserStatusName; role?: string; pageNumber?: number; pageSize?: number }, signal?: AbortSignal) =>
    api<PagedResult<UserResponse>>('GET', '/api/users', { query: filters, signal }),
  get: (id: string, signal?: AbortSignal) => api<UserResponse>('GET', `/api/users/${id}`, { signal }),
  setStatus: (id: string, status: UserStatusName, reason?: string) => api<void>('PUT', `/api/users/${id}/status`, { body: { status, reason: reason || null } }),
  remove: (id: string) => api<void>('DELETE', `/api/users/${id}`),
};

export const adminCentersApi = {
  search: (filters: { keyword?: string; status?: string; pageNumber?: number; pageSize?: number }, signal?: AbortSignal) =>
    api<PagedResult<SportCenterResponse>>('GET', '/api/sport-centers/admin', { query: filters, signal }),
  get: (id: string, signal?: AbortSignal) => api<SportCenterResponse>('GET', `/api/sport-centers/admin/${id}`, { signal }),
  suspend: (id: string) => api<{ cancelledBookings: number }>('POST', `/api/sport-centers/${id}/suspend`),
  reactivate: (id: string) => api<void>('POST', `/api/sport-centers/${id}/reactivate`),
};

/** Admin: read-only view of every center's services (owners manage them). */
export const adminServicesApi = {
  list: (filters: { status?: string; sportCenterId?: string; keyword?: string }, signal?: AbortSignal) =>
    api<ServiceResponse[]>('GET', '/api/services/admin', { query: filters, signal }),
};

export const adminBookingsApi = {
  list: (filters: { sportCenterId?: string; date?: string; status?: number; pageNumber?: number; pageSize?: number }, signal?: AbortSignal) =>
    api<PagedResult<OwnerBookingRow>>('GET', '/api/bookings/admin', { query: filters, signal }),
};

export const adminReviewsApi = {
  remove: (id: string) => api<void>('DELETE', `/api/reviews/admin/${id}`),
};
