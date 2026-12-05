import { api } from './client';
import type {
  FavoriteResponse,
  FieldAvailability,
  FieldResponse,
  LoginResponse,
  PagedResult,
  RatingSummary,
  ReviewResponse,
  SportCenterResponse,
} from './types';

export const authApi = {
  login: (email: string, password: string) =>
    api<LoginResponse>('POST', '/api/auth/login', { body: { email, password } }),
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
  search: (
    params: { sportCenterId: string; rating?: number; keyword?: string; pageNumber?: number; pageSize?: number },
    signal?: AbortSignal,
  ) => api<PagedResult<ReviewResponse>>('GET', '/api/reviews', { query: params, signal }),
  summary: (sportCenterId: string, signal?: AbortSignal) =>
    api<RatingSummary>('GET', `/api/reviews/summary/${sportCenterId}`, { signal }),
};

export const favoritesApi = {
  mine: (signal?: AbortSignal) => api<FavoriteResponse[]>('GET', '/api/favorites', { signal }),
  add: (sportCenterId: string) => api<FavoriteResponse>('POST', `/api/favorites/${sportCenterId}`),
  remove: (favoriteId: string) => api<void>('DELETE', `/api/favorites/${favoriteId}`),
};
