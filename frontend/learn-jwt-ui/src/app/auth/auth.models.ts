export const UserRoles = {
  Admin: 'Admin',
  User: 'User',
} as const;

export type UserRole = (typeof UserRoles)[keyof typeof UserRoles];

export interface AuthenticatedUser {
  id: string;
  email: string;
  fullName: string;
  roles: string[];
  tenantId: string;
  tenantName: string;
}

/** Same shape as the API's LoginResponse (login, register, refresh-token). */
export interface LoginResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: AuthenticatedUser;
  /** "DPoP" when the token is proof-of-possession bound, "Bearer" otherwise. */
  tokenType: 'Bearer' | 'DPoP';
}

export interface RegisterRequest {
  email: string;
  password: string;
  fullName: string;
  /** Sign-up creates this company (tenant) and makes the user its Admin. */
  companyName: string;
}
