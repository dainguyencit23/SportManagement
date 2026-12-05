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
  centerName: string;
  address: string;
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
