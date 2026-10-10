// ===================== Enums =====================

export type Currency = 'EGP' | 'USD' | 'EUR' | 'GBP';
export type Frequency = 'Weekly' | 'BiWeekly' | 'Monthly';
export type GroupStatus = 'Draft' | 'Pending' | 'Active' | 'Paused' | 'Completed' | 'Cancelled';
export type GroupCycleStatus = 'Pending' | 'Active' | 'Completed' | 'Cancelled';
export type GroupMemberRole = 'Owner' | 'Manager' | 'Collector' | 'Member' | 'Viewer';
export type GroupMemberStatus = 'Active' | 'Suspended' | 'Withdrawn' | 'Completed';
export type InstallmentStatus = 'Pending' | 'PartiallyPaid' | 'Paid' | 'Overdue' | 'Cancelled';
export type InvitationStatus = 'Pending' | 'Accepted' | 'Rejected' | 'Expired' | 'Cancelled';
export type NotificationType =
  | 'General'
  | 'Invitation'
  | 'Payment'
  | 'Installment'
  | 'Group'
  | 'Cycle'
  | 'System'
  | 'Support';
export type PaymentMethod = 'Cash' | 'VodafoneCash' | 'CreditCard' | 'Other';
export type PayoutStatus = 'Pending' | 'Paid' | 'Cancelled' | 'Failed';
export type AppRole = 'SuperAdmin' | 'Admin' | 'Finance' | 'Support' | 'Compliance' | 'Auditor' | 'User';
export type SubscriptionStatus = 'Active' | 'Expired' | 'Canceled';
export type BillingCycle = 'Monthly' | 'Yearly';

// ===================== Envelope =====================

export interface ApiResponse<T> {
  success: boolean;
  statusCode: number;
  message: string;
  data: T;
  errors?: string[] | null;
  traceId?: string | null;
  timestamp: string;
}

export interface PaginatedResponse<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

// ===================== Auth =====================

export interface RegisterPayload {
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string;
  password: string;
  acceptTerms: boolean;
}

/// Carries no tokens - registering no longer starts a session (see
/// LoginCommandHandler's EmailConfirmed check on the backend). `userId`
/// is what the registration page's inline phone-OTP step and the later
/// sign-in redirect key off of.
export interface RegisterResult {
  userId: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string;
  phoneNumberConfirmed: boolean;
  emailConfirmationRequired: boolean;
  phoneOtpSent: boolean;
}

export interface LoginPayload {
  email: string;
  password: string;
}

/// <summary>
/// When `requiresTwoFactor` is true, only `challengeToken` and
/// `maskedPhoneNumber` are populated - the password was correct but no
/// session exists yet. Otherwise this is a normal, immediate login result.
/// </summary>
export interface LoginResult {
  requiresTwoFactor: boolean;
  challengeToken?: string | null;
  maskedPhoneNumber?: string | null;
  userId?: string | null;
  firstName?: string | null;
  lastName?: string | null;
  email?: string | null;
  phoneNumber?: string | null;
  phoneNumberConfirmed?: boolean | null;
  roles?: AppRole[] | null;
  accessToken?: string | null;
  refreshToken?: string | null;
  refreshTokenExpiresAt?: string | null;
  requiresTermsAcceptance?: boolean;
  /** Only while requiresTwoFactor is true. */
  twoFactorMethod?: 'Sms' | 'Authenticator' | null;
}

export interface ForgotPasswordPayload {
  email: string;
}

export interface ResetPasswordPayload {
  userId: string;
  token: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ConfirmEmailPayload {
  userId: string;
  token: string;
}

export interface ResendEmailConfirmationPayload {
  email: string;
}

export interface RefreshTokenResult {
  accessToken: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
}

export interface AuthUser {
  userId: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string;
  phoneNumberConfirmed: boolean;
  roles: AppRole[];
}

// ===================== Phone verification =====================

export interface RequestPhoneVerificationPayload {
  phoneNumber?: string | null;
}

export interface RequestPhoneVerificationResult {
  maskedPhoneNumber: string;
}

export interface VerifyPhoneNumberPayload {
  phoneNumber: string;
  code: string;
}

export interface VerifyPhoneNumberResult {
  success: boolean;
}

// ===================== Registration-time phone verification =====================

/// Inline second step on the registration page - verifies the OTP sent by
/// POST /auth/register using the userId from RegisterResult, since no
/// session/bearer token exists yet at that point.
export interface VerifyRegistrationPhonePayload {
  userId: string;
  phoneNumber: string;
  code: string;
}

export interface ResendRegistrationPhoneOtpPayload {
  userId: string;
}

// ===================== Two-factor authentication =====================

export interface VerifyLoginTwoFactorPayload {
  challengeToken: string;
  code: string;
}

export interface ResendLoginTwoFactorPayload {
  challengeToken: string;
}

export interface TwoFactorStatusResult {
  twoFactorEnabled: boolean;
}

export interface TermsStatusResult {
  requiresAcceptance: boolean;
  currentVersion: string;
  acceptedVersion?: string | null;
  acceptedAt?: string | null;
}

export interface AcceptTermsResult {
  acceptedVersion: string;
  acceptedAt: string;
}

export interface TwoFactorStatusDetailsResult {
  twoFactorEnabled: boolean;
  phoneNumberConfirmed: boolean;
  authenticatorEnabled: boolean;
  recoveryCodesLeft: number;
}

export interface SetupAuthenticatorResult {
  sharedKey: string;
  otpAuthUri: string;
}

export interface RecoveryCodesResult {
  recoveryCodes: string[];
}

/** One signed-in device, from GET /auth/sessions. */
export interface SessionInfo {
  id: string;
  deviceLabel: string;
  ipAddress: string | null;
  signedInAt: string;
  lastActiveAt: string;
  expiresAt: string;
  isCurrent: boolean;
}

export interface RevokeOtherSessionsResult {
  revokedCount: number;
}

export interface ConfirmEnableTwoFactorPayload {
  code: string;
}

export interface DisableTwoFactorPayload {
  password: string;
}

export interface ChangePasswordPayload {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

// ===================== Profile =====================

export interface UserProfile {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  emailConfirmed: boolean;
  phoneNumber: string | null;
  phoneNumberConfirmed: boolean;
  twoFactorEnabled: boolean;
  externalNotificationsEnabled: boolean;
  smsFallbackEnabled: boolean;
  createdAt: string;
  profilePictureUrl: string | null;
}

export interface UpdateMyProfilePayload {
  firstName: string;
  lastName: string;
  externalNotificationsEnabled: boolean;
  smsFallbackEnabled: boolean;
}

// ===================== Guarantors =====================

export type GuarantorStatus = 'PendingConsent' | 'Active' | 'Rejected' | 'Revoked';

export interface GuarantorResponse {
  id: string;
  groupId: string;
  groupName: string;
  groupMemberId: string;
  memberName: string;
  guarantorUserId: string;
  guarantorName: string;
  guarantorEmail: string;
  requestedByUserId: string;
  requestedByName: string;
  status: GuarantorStatus;
  createdAt: string;
  respondedAt: string | null;
  rejectionReason: string | null;
  revokedAt: string | null;
  revocationReason: string | null;
}

// ===================== Trust Score =====================

export type TrustTier = 'NoHistory' | 'Poor' | 'Fair' | 'Good' | 'Excellent';

export interface TrustScoreResponse {
  userId: string;
  hasSufficientHistory: boolean;
  score: number;
  tier: TrustTier;
  totalGroupsJoined: number;
  completedGroupsCount: number;
  withdrawnGroupsCount: number;
  totalInstallmentsDue: number;
  paidOnTimeCount: number;
  paidLateCount: number;
  currentlyOverdueCount: number;
  onTimePaymentRatePercentage: number;
  reversedPaymentsCount: number;
  postPayoutDefaultCount: number;
  summary: string;
}

export interface UserLookupResponse {
  id: string;
  firstName: string;
  lastName: string;
  maskedEmail: string | null;
  maskedPhoneNumber: string | null;
}

// ===================== Dashboard =====================

export interface CurrencyDashboardTotals {
  currency: string;
  totalCollected: number;
  totalOutstanding: number;
  totalPayouts: number;
}

export interface DashboardResponse {
  groupsCount: number;
  activeGroupsCount: number;
  membersCount: number;
  // Broken out per currency (a user's groups aren't necessarily all the
  // same currency) instead of one summed figure - see CurrencyDashboardTotals.
  totals: CurrencyDashboardTotals[];
  overdueInstallments: number;
  upcomingInstallments: number;
}

// ===================== Groups =====================

export interface GroupResponse {
  id: string;
  name: string;
  description?: string | null;
  contributionAmount: number;
  frequency: Frequency;
  startDate: string;
  endDate?: string | null;
  currency: Currency;
  status: GroupStatus;
  membersCount: number;
  createdAt: string;
  createdBy?: string | null;
  updatedAt?: string | null;
  /** الدور الفعلي للمستخدم الحالي في هذه الجمعية تحديدًا - null لو مش عضو فيها (مثلاً أدمن عام بيتصفحها). */
  currentUserRole?: GroupMemberRole | null;
}

export interface GroupRequestPayload {
  name: string;
  description?: string | null;
  contributionAmount: number;
  frequency: Frequency;
  startDate: string;
  endDate?: string | null;
  currency: Currency;
}

export interface GroupQueryParameters {
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  status?: GroupStatus;
  frequency?: Frequency;
}

// ===================== Members =====================

export interface GroupMemberResponse {
  id: string;
  groupId: string;
  userId: string;
  firstName: string;
  lastName: string;
  email?: string | null;
  phone?: string | null;
  role: GroupMemberRole;
  status: GroupMemberStatus;
  joinDate: string;
  collectionOrder: number;
  contributionAmount: number;
  createdAt: string;
  updatedAt?: string | null;
}

export interface AddGroupMemberPayload {
  userId: string;
  role?: GroupMemberRole | null;
  collectionOrder?: number | null;
  contributionAmount?: number | null;
}

export interface UpdateGroupMemberPayload {
  role: GroupMemberRole;
  collectionOrder: number;
  contributionAmount: number;
}

export interface GroupMemberQueryParameters {
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  status?: GroupMemberStatus;
  role?: GroupMemberRole;
}

// ===================== Draw (قرعة) =====================

export interface GroupDrawResultItem {
  memberId: string;
  userId: string;
  firstName?: string | null;
  lastName?: string | null;
  collectionOrder: number;
}

export interface GroupDrawResponse {
  groupId: string;
  drawnAt: string;
  results: GroupDrawResultItem[];
}

// ===================== Cycles =====================

export interface GroupCycleResponse {
  id: string;
  groupId: string;
  cycleNumber: number;
  startDate: string;
  dueDate: string;
  beneficiaryMemberId: string;
  beneficiaryFirstName?: string | null;
  beneficiaryLastName?: string | null;
  expectedPayoutAmount: number;
  status: GroupCycleStatus;
  createdAt: string;
  updatedAt?: string | null;
}

// ===================== Installments =====================

export interface InstallmentResponse {
  id: string;
  groupId: string;
  groupCycleId: string;
  cycleNumber: number;
  groupMemberId: string;
  memberFirstName?: string | null;
  memberLastName?: string | null;
  amount: number;
  paidAmount: number;
  remainingAmount: number;
  status: InstallmentStatus;
  dueDate: string;
  paidAt?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

// ===================== Payments =====================

export interface PaymentAllocationResponse {
  id: string;
  installmentId: string;
  cycleNumber: number;
  allocatedAmount: number;
}

export interface PaymentResponse {
  id: string;
  groupId: string;
  groupMemberId: string;
  memberFirstName?: string | null;
  memberLastName?: string | null;
  amount: number;
  paymentDate: string;
  paymentMethod: PaymentMethod;
  referenceNumber?: string | null;
  notes?: string | null;
  recordedByUserId: string;
  recordedByName?: string | null;
  isReversed: boolean;
  reversedAt?: string | null;
  reversalReason?: string | null;
  allocations: PaymentAllocationResponse[];
  createdAt: string;
  updatedAt?: string | null;
}

export interface PaymentAllocationRequestItem {
  installmentId: string;
  amount: number;
}

export interface CreatePaymentPayload {
  groupId: string;
  groupMemberId: string;
  amount: number;
  paymentDate?: string | null;
  paymentMethod: PaymentMethod;
  referenceNumber?: string | null;
  notes?: string | null;
  allocations: PaymentAllocationRequestItem[];
}

export interface InitiateGatewayPaymentPayload {
  groupId: string;
  groupMemberId: string;
  amount: number;
  allocations: PaymentAllocationRequestItem[];
}

export interface GatewayPaymentInitiationResult {
  transactionId: string;
  checkoutUrl: string;
}

export type GatewayTransactionStatus = 'Pending' | 'Completed' | 'Failed';

export interface GatewayTransactionStatusResult {
  status: GatewayTransactionStatus;
  paymentId?: string | null;
  failureReason?: string | null;
  amount: number;
}

// ===================== Subscriptions =====================

export interface PlanResponse {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  monthlyPrice: number;
  yearlyPrice: number;
  currency: Currency | string;
  /** null = unlimited */
  maxActiveGroups?: number | null;
  /** null = unlimited */
  maxMembersPerGroup?: number | null;
  allowOnlinePayments: boolean;
  allowExternalNotifications: boolean;
  isDefault: boolean;
}

export interface SubscriptionResponse {
  id: string;
  plan: PlanResponse;
  status: SubscriptionStatus;
  billingCycle: BillingCycle;
  currentPeriodStart: string;
  currentPeriodEnd: string;
  canceledAt?: string | null;
  /** Current count of the user's non-terminal-status Groups, for showing usage against plan.maxActiveGroups. */
  activeGroupsCount: number;
}

export interface InitiateSubscriptionPaymentPayload {
  planCode: string;
  billingCycle: BillingCycle;
}

export interface SubscriptionPaymentInitiationResult {
  transactionId: string;
  checkoutUrl: string;
}

export interface SubscriptionTransactionStatusResult {
  transactionId: string;
  status: GatewayTransactionStatus;
  failureReason?: string | null;
  planId: string;
  planName: string;
}

// ===================== Cash Payment Requests =====================

export type CashPaymentRequestStatus = 'PendingConfirmation' | 'Confirmed' | 'Rejected' | 'Cancelled';

export interface CashPaymentRequestAllocationResponse {
  installmentId: string;
  cycleNumber: number;
  amount: number;
}

export interface CashPaymentRequestResponse {
  id: string;
  groupId: string;
  groupName: string;
  groupCurrency: string;
  groupMemberId: string;
  memberFirstName?: string | null;
  memberLastName?: string | null;
  requestedByUserId: string;
  requestedByName?: string | null;
  amount: number;
  notes?: string | null;
  status: CashPaymentRequestStatus;
  allocations: CashPaymentRequestAllocationResponse[];
  paymentId?: string | null;
  confirmedByUserId?: string | null;
  confirmedByName?: string | null;
  confirmedAt?: string | null;
  rejectedByUserId?: string | null;
  rejectedByName?: string | null;
  rejectedAt?: string | null;
  rejectionReason?: string | null;
  cancelledAt?: string | null;
  createdAt: string;
}

export interface CreateCashPaymentRequestPayload {
  groupMemberId: string;
  amount: number;
  notes?: string | null;
  allocations: PaymentAllocationRequestItem[];
}

// ===================== Payouts =====================

export interface PayoutResponse {
  id: string;
  groupId: string;
  groupCycleId: string;
  cycleNumber: number;
  beneficiaryMemberId: string;
  beneficiaryUserId: string;
  beneficiaryFirstName?: string | null;
  beneficiaryLastName?: string | null;
  amount: number;
  payoutDate: string;
  status: PayoutStatus;
  paymentMethod: PaymentMethod;
  referenceNumber?: string | null;
  notes?: string | null;
  recipientWalletNumber?: string | null;
  recordedByUserId?: string | null;
  recordedByName?: string | null;
  cancelledAt?: string | null;
  cancellationReason?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

// No payload needed: the beneficiary always claims straight into their
// own in-system wallet now (see PayoutWalletCredit on the backend).
export type RequestVodafoneCashPayoutPayload = Record<string, never>;

export interface PayPayoutPayload {
  notes?: string | null;
  payoutDate?: string | null;
}

// ===================== Invitations =====================

export interface InvitationResponse {
  id: string;
  groupId: string;
  groupName: string;
  invitedUserId: string;
  invitedUserFirstName: string;
  invitedUserLastName: string;
  token: string;
  status: InvitationStatus;
  expiresAt: string;
  createdAt: string;
}

// ===================== Notifications =====================

export interface NotificationResponse {
  id: string;
  title: string;
  message: string;
  type: NotificationType;
  isRead: boolean;
  createdAt: string;
  readAt?: string | null;
}

// ===================== Audit Logs =====================

export interface AuditLogResponse {
  id: string;
  userId: string;
  userName?: string | null;
  action: string;
  entityName: string;
  entityId: string;
  oldValues?: string | null;
  newValues?: string | null;
  ipAddress?: string | null;
  userAgent?: string | null;
  createdAt: string;
}

export interface FeatureFlagItem {
  id: string;
  key: string;
  description: string | null;
  isEnabled: boolean;
  rolloutPercentage: number;
  adminsOnly: boolean;
  updatedAt: string | null;
}

export interface FeatureFlagPayload {
  description: string | null;
  isEnabled: boolean;
  rolloutPercentage: number;
  adminsOnly: boolean;
}

export interface AuditLogFilterOptions {
  entityNames: string[];
  actions: string[];
}

// ===================== Admin =====================

export interface ImportGroupSummary {
  name: string;
  contributionAmount: number;
  frequency: string;
  currency: string;
  startDate: string;
  endDate: string | null;
  ownerEmail: string;
  ownerName: string;
}

export interface ImportMemberRowResult {
  row: number;
  email: string;
  status: 'ok' | 'warning' | 'error';
  message: string | null;
  fullName: string | null;
}

export interface GroupImportPreview {
  canCommit: boolean;
  group: ImportGroupSummary | null;
  members: ImportMemberRowResult[];
  errors: string[];
  inviteCount: number;
}

export interface GroupImportResult {
  groupId: string;
  groupName: string;
  invited: number;
}

export interface AdminAnalyticsCurrencyAmount {
  currency: string;
  amount: number;
}

export interface AdminGrowthPoint {
  month: string;
  newUsers: number;
  newGroups: number;
  collected: AdminAnalyticsCurrencyAmount[];
}

export interface AdminChurnPoint {
  month: string;
  activeAtStart: number;
  canceled: number;
  expired: number;
  /** 0-1 */
  churnRate: number;
}

export interface AdminCollectionSummary {
  currency: string;
  dueSoFar: number;
  collected: number;
  overdue: number;
  /** 0-1 */
  collectionRate: number;
}

export interface AdminGroupPerformance extends AdminCollectionSummary {
  groupId: string;
  name: string;
  status: string;
  activeMembers: number;
}

export interface AdminAnalyticsResponse {
  growth: AdminGrowthPoint[];
  churn: AdminChurnPoint[];
  collectionByCurrency: AdminCollectionSummary[];
  groupPerformance: AdminGroupPerformance[];
  generatedAt: string;
}

export interface AdminCurrencyTotals {
  currency: string;
  totalCollected: number;
  totalOutstanding: number;
  totalPayouts: number;
}

export interface AdminDashboardResponse {
  totalUsers: number;
  activeUsers: number;
  inactiveUsers: number;
  newUsersLast7Days: number;
  totalGroups: number;
  activeGroups: number;
  pausedGroups: number;
  completedGroups: number;
  cancelledGroups: number;
  totalMembers: number;
  totals: AdminCurrencyTotals[];
}

export interface AdminUserListItem {
  id: string;
  fullName: string;
  email: string;
  phoneNumber?: string | null;
  emailConfirmed: boolean;
  phoneNumberConfirmed: boolean;
  isActive: boolean;
  roles: string[];
  groupsCount: number;
  createdAt: string;
  lastLoginAt?: string | null;
}

export interface AdminUserGroupMembership {
  groupId: string;
  groupName: string;
  role: string;
  status: string;
}

export interface AdminUserDetailResponse {
  id: string;
  fullName: string;
  email: string;
  phoneNumber?: string | null;
  emailConfirmed: boolean;
  phoneNumberConfirmed: boolean;
  twoFactorEnabled: boolean;
  isActive: boolean;
  roles: string[];
  createdAt: string;
  lastLoginAt?: string | null;
  groups: AdminUserGroupMembership[];
}

export interface AdminGroupListItem {
  id: string;
  name: string;
  status: string;
  currency: string;
  contributionAmount: number;
  frequency: string;
  membersCount: number;
  ownerName?: string | null;
  startDate: string;
  createdAt: string;
}

// ===================== Admin: Subscriptions =====================

export interface AdminPlanListItem {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  monthlyPrice: number;
  yearlyPrice: number;
  currency: Currency | string;
  maxActiveGroups?: number | null;
  maxMembersPerGroup?: number | null;
  allowOnlinePayments: boolean;
  allowExternalNotifications: boolean;
  isDefault: boolean;
  isActive: boolean;
  sortOrder: number;
  activeSubscribersCount: number;
}

export interface AdminPlanPayload {
  code?: string; // only used/required on create - the backend rejects it on update
  name: string;
  description?: string | null;
  monthlyPrice: number;
  yearlyPrice: number;
  currency: Currency;
  maxActiveGroups?: number | null;
  maxMembersPerGroup?: number | null;
  allowOnlinePayments: boolean;
  allowExternalNotifications: boolean;
  isActive: boolean;
  sortOrder: number;
}

export interface AdminSubscriptionListItem {
  id: string;
  userId: string;
  userFullName: string;
  userEmail: string;
  planId: string;
  planName: string;
  planCode: string;
  status: SubscriptionStatus | string;
  billingCycle: BillingCycle | string;
  currentPeriodStart: string;
  currentPeriodEnd: string;
  canceledAt?: string | null;
  createdAt: string;
}

export interface AdminPlanSubscriberCount {
  planId: string;
  planName: string;
  planCode: string;
  count: number;
}

export interface AdminSubscriptionStatsResponse {
  totalSubscriptions: number;
  activeSubscriptions: number;
  canceledSubscriptions: number;
  expiredSubscriptions: number;
  paidActiveSubscriptions: number;
  activeByPlan: AdminPlanSubscriberCount[];
  /** Normalized monthly run-rate (yearly plans / 12), grouped by currency - not actual money collected to date. */
  estimatedMonthlyRevenue: { currency: string; amount: number }[];
}

export interface AdminSetUserSubscriptionPayload {
  planId: string;
  billingCycle: BillingCycle;
  currentPeriodEnd: string;
}

// ===================== Reports =====================

export interface GroupSummaryReportResponse {
  groupId: string;
  groupName: string;
  status: GroupStatus;
  contributionAmount: number;
  frequency: Frequency;
  currency: Currency;
  startDate: string;
  endDate?: string | null;
  totalMembers: number;
  activeMembers: number;
  totalCycles: number;
  completedCycles: number;
  totalCollected: number;
  totalOutstanding: number;
  totalPayouts: number;
  overdueInstallmentsCount: number;
  completionPercentage: number;
}

export interface GroupFinancialReportResponse {
  groupId: string;
  from?: string | null;
  to?: string | null;
  totalCollected: number;
  paymentsCount: number;
  totalReversed: number;
  reversedPaymentsCount: number;
  totalOutstanding: number;
  totalPayouts: number;
  payoutsCount: number;
  collectionRatePercentage: number;
  collectedByPaymentMethod: Record<string, number>;
}

export interface MemberReportLine {
  memberId: string;
  firstName?: string | null;
  lastName?: string | null;
  role: GroupMemberRole;
  status: GroupMemberStatus;
  collectionOrder: number;
  joinDate: string;
  contributionAmount: number;
  totalDue: number;
  totalPaid: number;
  totalOutstanding: number;
  overdueInstallmentsCount: number;
  hasReceivedPayout: boolean;
}

export interface GroupMembersReportResponse {
  groupId: string;
  totalCount: number;
  members: MemberReportLine[];
}

export interface InstallmentReportLine {
  installmentId: string;
  cycleNumber: number;
  memberId: string;
  memberFirstName?: string | null;
  memberLastName?: string | null;
  amount: number;
  paidAmount: number;
  remainingAmount: number;
  status: InstallmentStatus;
  dueDate: string;
  paidAt?: string | null;
}

export interface GroupInstallmentsReportResponse {
  groupId: string;
  totalAmount: number;
  totalPaid: number;
  totalRemaining: number;
  countByStatus: Record<string, number>;
  items: InstallmentReportLine[];
}

export interface OverdueInstallmentReportLine {
  installmentId: string;
  cycleNumber: number;
  memberId: string;
  memberFirstName?: string | null;
  memberLastName?: string | null;
  amount: number;
  paidAmount: number;
  remainingAmount: number;
  dueDate: string;
  daysOverdue: number;
}

export interface GroupOverdueReportResponse {
  groupId: string;
  overdueCount: number;
  affectedMembersCount: number;
  totalOverdueAmount: number;
  items: OverdueInstallmentReportLine[];
}

export interface PayoutReportLine {
  payoutId: string;
  cycleNumber: number;
  beneficiaryMemberId: string;
  beneficiaryFirstName?: string | null;
  beneficiaryLastName?: string | null;
  amount: number;
  status: PayoutStatus;
  payoutDate: string;
}

export interface GroupPayoutsReportResponse {
  groupId: string;
  totalPaid: number;
  paidCount: number;
  totalPending: number;
  pendingCount: number;
  totalCancelled: number;
  cancelledCount: number;
  items: PayoutReportLine[];
}

export interface MemberReportResponse {
  memberId: string;
  groupId: string;
  groupName: string;
  firstName?: string | null;
  lastName?: string | null;
  role: GroupMemberRole;
  status: GroupMemberStatus;
  collectionOrder: number;
  joinDate: string;
  contributionAmount: number;
  totalInstallments: number;
  paidInstallmentsCount: number;
  partiallyPaidInstallmentsCount: number;
  overdueInstallmentsCount: number;
  pendingInstallmentsCount: number;
  totalDue: number;
  totalPaid: number;
  totalOutstanding: number;
  paymentsCount: number;
  totalPaymentsAmount: number;
  hasReceivedPayout: boolean;
  payoutAmount?: number | null;
  payoutDate?: string | null;
}

// ---- KYC ----

export type KycStatusValue = 'NotSubmitted' | 'Pending' | 'Approved' | 'Rejected';

export interface MyKycStatus {
  verificationId: string | null;
  status: KycStatusValue;
  submittedAt: string | null;
  reviewedAt: string | null;
  rejectionReason: string | null;
}

export interface AdminKycVerificationListItem {
  id: string;
  userId: string;
  userFullName: string;
  userEmail: string;
  fullNameOnId: string | null;
  status: KycStatusValue;
  submittedAt: string;
}

// ---- Wallet ----

/**
 * A withdrawal debits the wallet as soon as it is requested and is refunded
 * only if an admin rejects it, so:
 *   balance         = available now (spendable / withdrawable)
 *   reservedBalance = the member's still-Pending withdrawal requests
 *   totalBalance    = balance + reservedBalance
 */
export interface MyWallet {
  balance: number;
  currency: string;
  reservedBalance: number;
  totalBalance: number;
  pendingWithdrawalsCount: number;
  totals: WalletLifetimeTotals;
}

/** All-time sums - always positive numbers. */
export interface WalletLifetimeTotals {
  topUps: number;
  payoutCredits: number;
  installmentPayments: number;
  withdrawn: number;
}

export interface WalletWithdrawalItem {
  id: string;
  amount: number;
  method: WithdrawalMethod;
  destination: string;
  status: WalletWithdrawalStatusValue;
  rejectionReason: string | null;
  createdAt: string;
  reviewedAt: string | null;
}

/** Which Paymob integration a wallet top-up is paid through (see backend WalletTopUpMethods). */
export type WalletTopUpMethod = 'Card' | 'MobileWallet' | 'InstaPay' | 'Fawry';

/**
 * A method this server has set up. isDeferred = paid later, away from the browser (Fawry).
 * flow: 'PaymobCheckout' = redirect to Paymob's hosted page; the others are in-app screens:
 * 'InstaPayTransfer' (manual transfer + reference number), 'MobileWalletSms' (wallet number ->
 * SMS payment link) and 'FawryReference' (a code to pay at a Fawry outlet).
 */
export type WalletTopUpFlow = 'PaymobCheckout' | 'InstaPayTransfer' | 'MobileWalletSms' | 'FawryReference';

export interface WalletTopUpMethodOption {
  method: WalletTopUpMethod;
  isDeferred: boolean;
  flow: WalletTopUpFlow;
}

/** Result of POST /wallet/top-up. checkoutUrl is null for the in-app InstaPay flow. */
export interface WalletTopUpInitiation {
  transactionId: string;
  checkoutUrl: string | null;
  flow: WalletTopUpFlow;
}

export interface InstaPayReceiver {
  name: string;
  address: string;
  /** https link that opens the InstaPay app, when the server has one configured. */
  payUrl: string | null;
}

/** One manual InstaPay top-up. Pending = still to transfer/confirm, UnderReview = waiting for an admin. */
export interface InstaPayTopUp {
  transactionId: string;
  amount: number;
  currency: string;
  status: WalletTopUpStatusValue;
  referenceNumber: string | null;
  rejectionReason: string | null;
  receiver: InstaPayReceiver;
  createdAt: string;
}

/** An unfinished top-up that has its own in-app screen (InstaPay / mobile wallet / Fawry). */
export interface OpenTopUpListItem {
  transactionId: string;
  method: 'InstaPay' | 'MobileWallet' | 'Fawry';
  amount: number;
  /** AwaitingTransfer | UnderReview (InstaPay) or AwaitingStart | Starting | AwaitingPayment (wallet / Fawry). */
  stage: string;
  createdAt: string;
}

/** The in-app mobile-wallet / Fawry top-up. fawryReference is only set while a Fawry code awaits payment. */
export interface NativeTopUp {
  transactionId: string;
  method: 'MobileWallet' | 'Fawry';
  amount: number;
  currency: string;
  status: WalletTopUpStatusValue;
  stage: 'AwaitingStart' | 'Starting' | 'AwaitingPayment' | 'Completed' | 'Failed';
  fawryReference: string | null;
  failureReason: string | null;
  createdAt: string;
}

export interface AdminInstaPayTopUpItem {
  id: string;
  userId: string;
  userFullName: string;
  userEmail: string;
  amount: number;
  referenceNumber: string | null;
  status: WalletTopUpStatusValue;
  failureReason: string | null;
  createdAt: string;
  reviewedAt: string | null;
}

/** DB-backed outcome of one wallet top-up checkout (GET /wallet/top-up/...). */
export type WalletTopUpStatusValue = 'Pending' | 'UnderReview' | 'Completed' | 'Failed';

export interface WalletTopUpStatus {
  transactionId: string;
  merchantOrderId: string;
  status: WalletTopUpStatusValue;
  amount: number;
  currency: string;
  failureReason: string | null;
  createdAt: string;
}

export type WalletTransactionTypeValue = 'TopUp' | 'Withdrawal' | 'InstallmentPayment' | 'Refund' | 'PayoutCredit';

export interface WalletTransactionItem {
  id: string;
  type: WalletTransactionTypeValue;
  amount: number;
  balanceAfter: number;
  description: string;
  createdAt: string;
}

export type WalletWithdrawalStatusValue = 'Pending' | 'Completed' | 'Rejected';

// Matches Gam3eya.Domain.Enums.WithdrawalMethod. This is a closed list, not
// free text, by design - see RequestWalletWithdrawalCommandValidator for
// why the Destination format check depends on which of these is picked.
export type WithdrawalMethod = 'PayPal' | 'MobileWallet' | 'InstapayPhone' | 'InstapayLink';

export interface AdminWalletWithdrawalListItem {
  id: string;
  userId: string;
  userFullName: string;
  userEmail: string;
  amount: number;
  method: WithdrawalMethod;
  destination: string;
  status: WalletWithdrawalStatusValue;
  createdAt: string;
}

export type SupportTicketStatus = 'Open' | 'InProgress' | 'WaitingForCustomer' | 'Resolved' | 'Closed';
export type SupportTicketPriority = 'Low' | 'Normal' | 'High' | 'Urgent';
export type SupportTicketCategory = 'General' | 'Account' | 'Payment' | 'Wallet' | 'Group' | 'Technical' | 'Other';

export interface SupportTicketListItem {
  id: string;
  number: number;
  ticketNumber: string;
  subject: string;
  category: SupportTicketCategory;
  priority: SupportTicketPriority;
  status: SupportTicketStatus;
  createdAt: string;
  lastMessageAt: string;
  lastMessageFromStaff: boolean;
  rating: number | null;
}

export interface AdminSupportTicketListItem extends SupportTicketListItem {
  userId: string;
  userFullName: string;
  userEmail: string | null;
  assignedToUserId: string | null;
  assignedToName: string | null;
}

export interface SupportMessage {
  id: string;
  senderUserId: string;
  senderName: string;
  isFromStaff: boolean;
  isInternalNote: boolean;
  body: string;
  createdAt: string;
}

export interface SupportTicketDetail {
  id: string;
  number: number;
  ticketNumber: string;
  subject: string;
  category: SupportTicketCategory;
  priority: SupportTicketPriority;
  status: SupportTicketStatus;
  createdAt: string;
  lastMessageAt: string;
  resolvedAt: string | null;
  closedAt: string | null;
  rating: number | null;
  ratingComment: string | null;
  userId: string;
  userFullName: string;
  userEmail: string | null;
  userPhoneNumber: string | null;
  assignedToUserId: string | null;
  assignedToName: string | null;
  messages: SupportMessage[];
}

export interface SupportStats {
  open: number;
  inProgress: number;
  waitingForCustomer: number;
  resolved: number;
  closed: number;
  unassignedActive: number;
  averageRating: number | null;
  ratedCount: number;
}

// ===================== Staff (back-office team) =====================

export interface StaffMember {
  id: string;
  fullName: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber?: string | null;
  isActive: boolean;
  emailConfirmed: boolean;
  roles: string[];
  permissions: string[];
  createdAt: string;
  lastLoginAt?: string | null;
}

export interface StaffRoleInfo {
  role: string;
  label: string;
  description: string;
  permissions: string[];
}

export interface StaffAccess {
  roles: string[];
  permissions: string[];
}

export interface CreateStaffPayload {
  email: string;
  firstName: string;
  lastName: string;
  phoneNumber?: string | null;
  roles: string[];
}

export interface CreateStaffResult {
  id: string;
  invitationEmailSent: boolean;
}
