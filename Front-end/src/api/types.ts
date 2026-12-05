// Response shapes of the SportManagement API (ASP.NET Core, camelCase JSON).
// Status fields on centers and fields are strings; most other enums are numbers.

export interface PagedResult<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface FieldResponse {
  id: string;
  sportCenterId: string;
  fieldName: string;
  fieldType: string;
  pricePerSlot: number;
  status: string;
  createdAt: string;
}

export interface SportCenterImage {
  id: string;
  imageUrl: string;
}

export interface SportCenterResponse {
  id: string;
  /** Set by the API on every center response; used by admin screens to look up the owner. */
  ownerId?: string;
  centerName: string;
  /** Street part only (house number, street). */
  address: string;
  wardCode?: string | null;
  wardName?: string | null;
  provinceCode?: string | null;
  provinceName?: string | null;
  /** Address, ward and province joined for display. */
  fullAddress?: string;
  description?: string | null;
  status: string;
  createdAt: string;
  thumbnailUrl?: string | null;
  averageRating?: number | null;
  reviewCount: number;
  images?: SportCenterImage[] | null;
  fields?: FieldResponse[] | null;
}

export interface AvailableSlot {
  slotId: string;
  startTime: string; // "HH:mm:ss"
  endTime: string;
  isAvailable: boolean;
}

export interface FieldAvailability {
  fieldId: string;
  fieldName: string;
  bookingDate: string;
  slots: AvailableSlot[];
}

export interface ReviewResponse {
  id: string;
  sportCenterId: string;
  bookingId: string;
  userId: string;
  userName: string;
  userAvatarUrl?: string | null;
  rating: number;
  comment?: string | null;
  createdAt: string;
}

export interface RatingSummary {
  average?: number | null;
  count: number;
}

export interface FavoriteSportCenter {
  id: string;
  centerName: string;
  address: string;
  fullAddress?: string;
  description?: string | null;
  status: string;
  imageUrl?: string | null;
  minPricePerSlot?: number | null;
  averageRating?: number | null;
  reviewCount: number;
}

export interface FavoriteResponse {
  id: string;
  createdAt: string;
  sportCenter: FavoriteSportCenter;
}

export interface LoginResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  userId: string;
  name: string;
  roles: string[];
  status: string;
}

/** ASP.NET Core ProblemDetails, returned by the global exception handler and model validation. */
export interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}

export type RegisterRole = 'Player' | 'Owner';

export interface RegisterResponse {
  userId: string;
  name: string;
  email: string;
  roles: string[];
  status: string;
}

export interface UserResponse {
  id: string;
  name: string;
  email: string;
  phoneNumber?: string | null;
  avatarUrl?: string | null;
  status: string;
  roles: string[];
  createdAt: string;
  updatedAt?: string | null;
}

export interface NotificationItem {
  id: string;
  title: string;
  message: string;
  type: number;
  bookingId?: string | null;
  recoveryId?: string | null;
  isRead?: boolean | null;
  createdAt?: string | null;
}

export interface NotificationList {
  notifications: NotificationItem[];
  totalCount: number;
  unreadCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

export interface HoldSlotResponse {
  isSuccess: boolean;
  holdSlotId: string;
  fieldId: string;
  bookingDate: string; // "yyyy-MM-dd"
  timeSlotIds: string[];
  expiresAt?: string | null; // UTC
  message: string;
}

export interface ServiceResponse {
  id: string;
  serviceName: string;
  price: number;
  type?: string | null;
  description?: string | null;
  status: string;
  createdAt: string;
  /** Owning sport center (null for legacy global services). */
  sportCenterId?: string | null;
  sportCenterName?: string | null;
  /** Fields of that center that offer the service. */
  fieldIds: string[];
}

/** Numeric BookingStatus enum from the API. */
export const BookingStatus = {
  Pending: 1,
  Confirmed: 2,
  RecoveryRequired: 3,
  Completed: 4,
  Cancelled: 5,
  Expired: 6,
  NoShow: 7,
} as const;

/** Numeric PaymentStatus enum from the API. */
export const PaymentStatus = {
  Pending: 1,
  Processing: 2,
  Succeeded: 3,
  Failed: 4,
  Cancelled: 5,
} as const;

export const PaymentMethod = { Cash: 1, BankTransfer: 2, VNPay: 3 } as const;

export interface PaymentResponse {
  id: string;
  bookingId: string;
  amount: number;
  paymentMethod?: number | null;
  status: number;
  paidAt?: string | null;
  createdAt: string;
  expiresAt?: string | null;
  gatewayTransactionNo?: string | null;
  gatewayResponseCode?: string | null;
}

export interface BookingSlot {
  id: string;
  bookingId: string;
  slotId: string;
  startTime?: string | null;
  endTime?: string | null;
}

export interface BookingServiceItem {
  id: string;
  bookingId: string;
  serviceId: string;
  serviceName: string;
  quantity: number;
  price: number;
}

export interface BookingResponse {
  id: string;
  userId: string;
  fieldId: string;
  bookingDate?: string | null;
  totalPrice: number;
  status: number;
  checkInCode?: string | null;
  createdAt: string;
  cancelledAt?: string | null;
  cancellationReason?: string | null;
}

export interface BookingDetail extends BookingResponse {
  bookingSlots: BookingSlot[];
  bookingServices: BookingServiceItem[];
  payments: PaymentResponse[];
}

export interface CreatePaymentResponse {
  payment: PaymentResponse;
  paymentUrl: string;
}

export interface VnPayReturnResponse {
  success: boolean;
  paymentId?: string | null;
  responseCode?: string | null;
  message: string;
}

export interface CancellationEligibility {
  isAllowed: boolean;
  reason?: string | null;
  refundPercentage: number;
  refundAmount: number;
  isRefundSupported: boolean;
}

/** Numeric RefundStatus enum from the API. */
export const RefundStatus = {
  Pending: 1,
  Processing: 2,
  Succeeded: 3,
  Failed: 4,
  Approved: 5,
  Rejected: 6,
} as const;

export interface RefundDetail {
  refundId: string;
  bookingId: string;
  paymentId: string;
  amount: number;
  reason?: string | null;
  status: number;
  createdAt: string;
  gatewayTransactionNo?: string | null;
  gatewayResponseCode?: string | null;
  reviewedAt?: string | null;
  rejectReason?: string | null;
  refundedAt?: string | null;
}

export interface TransactionRow {
  transactionId: string;
  bookingId: string;
  paymentId: string;
  rowType: 'Payment' | 'Refund' | string;
  amount: number;
  /** PaymentStatus for payment rows, RefundStatus for refund rows. */
  status: number;
  createdAt: string;
  gatewayTransactionNo?: string | null;
  gatewayResponseCode?: string | null;
}

export interface RecoveryOption {
  optionId: string;
  fieldId: string;
  fieldName: string;
  sportCenterId: string;
  sportCenterName: string;
  /** Street address, ward and province of the replacement field's center. */
  sportCenterAddress?: string;
  bookingDate: string;
  timeSlotIds: string[];
  price: number;
  /** Option price minus the original field price (≤ 0; negative = cheaper, refunded). */
  priceDifference: number;
  /** Match score 0–100. */
  score: number;
}

export interface RecoveryOptions {
  recoveryId: string;
  /** The booking's first slot start, in the server's local time (no zone). */
  expiresAt: string;
  options: RecoveryOption[];
}

export interface RecoveryResult {
  isSuccess: boolean;
  recoveryId: string;
  bookingId?: string | null;
  selectedOptionId?: string | null;
  priceDifference?: { originalPrice: number; newPrice: number; difference: number; adjustmentType: number } | null;
  message: string;
}

/* ---------- Owner portal ---------- */

/** One booking of the owner's centers (GET /api/bookings/owner). Has no check-in code. */
export interface OwnerBookingRow {
  id: string;
  bookingDate?: string | null;
  status: number;
  totalPrice: number;
  createdAt: string;
  fieldId: string;
  fieldName: string;
  fieldType: string;
  sportCenterId: string;
  sportCenterName: string;
  playerId: string;
  playerName?: string | null;
  playerPhone?: string | null;
  bookingSlots: BookingSlot[];
}

/** Result of POST /api/fields/{id}/close. */
export interface FieldClosureResult {
  affectedBookings: number;
  optionsOffered: number;
  cancelledNoReplacement: number;
  failed: number;
}

/** Row of GET /api/refunds/pending and /api/refunds/failed. */
export interface OwnerRefundRow {
  refundId: string;
  bookingId: string;
  paymentId: string;
  amount: number;
  reason?: string | null;
  createdAt: string;
  playerName?: string | null;
  bookingDate?: string | null;
  status: number;
  gatewayResponseCode?: string | null;
}

/** Field status names as the API sends them. */
export type FieldStatusName = 'Active' | 'Inactive' | 'Maintenance' | 'Closed';

/** Vietnamese province-level unit (34 since 2025-07-01). */
export interface Province {
  code: string;
  name: string;
  /** "City" (Thành phố) or "Province" (Tỉnh). */
  type: string;
}

/** Ward, commune or special zone of one province. */
export interface Ward {
  code: string;
  name: string;
  /** "Ward" (Phường), "Commune" (Xã) or "SpecialZone" (Đặc khu). */
  type: string;
  provinceCode: string;
}
