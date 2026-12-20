namespace QoraHub.Contracts;

/// <summary>Uniform error body for every API/UI error. See docs/ARCHITECTURE.md §5.</summary>
public sealed record ApiError(string Code, string Message, string? TraceId);

/// <summary>Stable machine-readable error codes. Never rename an existing code.</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string NotFound = "not_found";
    public const string Forbidden = "forbidden";
    public const string Unauthenticated = "unauthenticated";
    public const string ConcurrencyConflict = "concurrency_conflict";
    public const string Internal = "internal_error";

    // Setup
    public const string ClubAlreadyExists = "club_already_exists";

    // Staff / auth
    public const string InvalidPin = "invalid_pin";
    /// <summary>R-STAFF-1 (0.52): no such name/phone or a wrong PIN — one answer for both.</summary>
    public const string InvalidLogin = "invalid_login";
    /// <summary>R-STAFF-1: two active employees with this name — sign in with the phone.</summary>
    public const string LoginAmbiguous = "login_ambiguous";
    public const string PinFormat = "pin_format";
    public const string PinConfirmationMismatch = "pin_confirmation_mismatch";
    public const string EmployeeLocked = "employee_locked";
    public const string EmployeeBlocked = "employee_blocked";
    public const string PinChangeRequired = "pin_change_required";
    public const string LastOwner = "last_owner";
    public const string OwnerOnly = "owner_only";
    public const string RoleNameTaken = "role_name_taken";
    public const string RoleInUse = "role_in_use";
    public const string SystemRoleReadOnly = "system_role_readonly";
    public const string UnknownPermission = "unknown_permission";

    // Common
    public const string NameTaken = "name_taken";
    public const string AlreadyProcessed = "already_processed";
    /// <summary>Audit 2026-10-03: the same OperationId was sent again with other inputs (amount, client, tariff…).</summary>
    public const string OperationReused = "operation_reused";

    // Shifts
    public const string ShiftNotOpen = "shift_not_open";
    public const string ShiftAlreadyOpen = "shift_already_open";

    // Places
    public const string PlaceNameTaken = "place_name_taken";
    public const string PlaceBusy = "place_busy";
    public const string PlaceUnavailable = "place_unavailable";
    public const string PlaceHasActiveSession = "place_has_active_session";
    public const string UnsupportedForConsole = "unsupported_for_console";
    public const string PlaceKindMismatch = "place_kind_mismatch";
    /// <summary>R-SES-TRANSFER-ZONE: a session moves only to a place of the same zone.</summary>
    public const string TransferOtherZone = "transfer_other_zone";

    // Tariffs
    public const string TariffNotApplicable = "tariff_not_applicable";
    public const string TariffOutsideWindow = "tariff_outside_window";
    public const string TariffInactive = "tariff_inactive";

    // Clients / money
    public const string PhoneInvalid = "phone_invalid";
    public const string PhoneTaken = "phone_taken";
    public const string ClientBlocked = "client_blocked";
    public const string ClientHasActiveSession = "client_has_active_session";
    /// <summary>R-SES-KEEP (1.2): the client's kept package runs in another zone (args: zone, end «HH:mm»).</summary>
    public const string PackageOtherZone = "package_other_zone";
    public const string ClientHasBalanceOrDebt = "client_has_balance_or_debt";
    public const string InsufficientBalance = "insufficient_balance";
    public const string AmountInvalid = "amount_invalid";
    public const string PaymentMethodInvalid = "payment_method_invalid";
    public const string GuestContactRequired = "guest_contact_required";
    public const string InsufficientBonus = "insufficient_bonus";

    // Clients on PCs (Phase 4)
    public const string InvalidCredentials = "invalid_credentials";
    public const string ClientLocked = "client_locked";
    /// <summary>R-CLI-LOCK (0.26): too many wrong passwords again and again — only an administrator unlocks the sign-in.</summary>
    public const string ClientLockedAdmin = "client_locked_admin";
    /// <summary>R-CLI-PWD (0.26): changing the password in the profile needs the current one.</summary>
    public const string CurrentPasswordWrong = "current_password_wrong";
    public const string NoPassword = "no_password";
    /// <summary>R-CARE-REF (0.26): no client has this friend code.</summary>
    public const string ReferralCodeInvalid = "referral_code_invalid";
    /// <summary>R-CARE-BDAY (0.26): only the owner changes a birth date already entered.</summary>
    public const string BirthDateLocked = "birth_date_locked";
    public const string PasswordFormat = "password_format";
    public const string PasswordChangeRequired = "password_change_required";
    public const string ClientNotLoggedIn = "client_not_logged_in";
    /// <summary>R-STAFF-PLAY: the staff account has played its daily limit.</summary>
    public const string StaffLimitReached = "staff_limit_reached";
    /// <summary>R-STAFF-PLAY: a staff account plays free — no tariff is sold to it.</summary>
    public const string StaffNoSale = "staff_no_sale";
    public const string ServerOffline = "server_offline";
    public const string ImportInvalid = "import_invalid";

    // Games (Phase 5)
    public const string GamePathInvalid = "game_path_invalid";
    public const string GamePathNotAllowed = "game_path_not_allowed";
    public const string GameNotInstalled = "game_not_installed";
    public const string GameNeedsSession = "game_needs_session";
    /// <summary>The same game was started less than 30 s ago — it is still opening (no second copy).</summary>
    public const string GameStarting = "game_starting";
    public const string GameDisabled = "game_disabled";
    public const string CoverInvalid = "cover_invalid";
    /// <summary>R-GAME-ACC (0.41): every club account with this game is in use on other PCs.</summary>
    public const string GameAccountsBusy = "game_accounts_busy";
    /// <summary>R-GAME-ACC: the club already has an account with this login.</summary>
    public const string GameAccountLoginTaken = "game_account_login_taken";
    /// <summary>R-GAME-ACC: Steam is not installed on this PC (or could not be started).</summary>
    public const string GameAccountSteamMissing = "game_account_steam_missing";
    /// <summary>R-GAME-ACC: the Steam Guard secret is not a shared_secret (base64 of 20 bytes).</summary>
    public const string GameAccountSecretInvalid = "game_account_secret_invalid";
    /// <summary>R-SHELL-BG (0.41): a page has its 10 pictures already.</summary>
    public const string SlidesFull = "slides_full";

    // Updates (Phase 7)
    public const string PackageInvalid = "package_invalid";
    public const string PackageExists = "package_exists";
    /// <summary>R-SERVER-UPD (0.40): the server update cannot be started on this computer (not the Windows service) / now.</summary>
    /// <summary>Update: close the shift first (the program restarts for 1–2 minutes).</summary>
    public const string UpdateShiftOpen = "update_shift_open";
    public const string ServerUpdateNotHere = "server_update_not_here";
    /// <summary>R-SERVER-UPD (0.40): a session runs or a switch is going on — the server is not restarted now.</summary>
    public const string ServerUpdateBusy = "server_update_busy";
    /// <summary>R-DISK-LOW (1.6.1): too little free space on the server's disk — the update would break half way.</summary>
    public const string ServerUpdateNoSpace = "server_update_no_space";

    // Shop (Phase 8)
    public const string OutOfStock = "out_of_stock";
    public const string ProductInactive = "product_inactive";
    public const string SaleNotCompleted = "sale_not_completed";
    /// <summary>0.69 R-SHOP-TAB: goods go on the bill only of a running «оплата позже» session.</summary>
    public const string TabPostpaidOnly = "tab_postpaid_only";
    /// <summary>0.87 R-SHOP-TAB-6: a cancelled «оплата позже» session has goods on its bill — choose how they are paid.</summary>
    public const string TabPaymentRequired = "tab_payment_required";
    /// <summary>0.71 R-SHOP-BARCODE: the code is already on another product (Args: code, product).</summary>
    /// <summary>Stage 1: the product's price changed after it was put in the cart — the cart shows the new price.</summary>
    public const string PriceChanged = "price_changed";
    /// <summary>Stage 1: more than was bought (minus what was already returned).</summary>
    public const string ReturnTooMuch = "return_too_much";
    public const string BarcodeTaken = "barcode_taken";
    /// <summary>0.71 R-SHOP-BARCODE: not a barcode (3…48 latin letters / digits).</summary>
    public const string BarcodeInvalid = "barcode_invalid";

    // Bookings (Phase 9)
    public const string BookingOverlap = "booking_overlap";
    /// <summary>0.97 R-BOOK-6: one of the chosen places is already booked for that time (Args: place).</summary>
    public const string BookingOverlapPlace = "booking_overlap_place";
    public const string PlaceReserved = "place_reserved";
    public const string BookingNotScheduled = "booking_not_scheduled";
    public const string BookingInPast = "booking_in_past";

    // Sessions
    public const string SessionNotActive = "session_not_active";
    public const string CancelWindowExpired = "cancel_window_expired";
    public const string ExtendNotLater = "extend_not_later";
    public const string NoPerMinuteRate = "no_per_minute_rate";
    public const string PostpaidFinishRequired = "postpaid_finish_required";
    /// <summary>Phase 14 (R-SES-13a): «оплата позже» is for guests only; clients have the per-minute tariff.</summary>
    public const string PostpaidGuestsOnly = "postpaid_guests_only";
    /// <summary>Phase 14: the admin mode on a PC — wrong technical PIN (or too many attempts).</summary>
    public const string TechPinInvalid = "tech_pin_invalid";
    public const string SessionIsPostpaid = "session_is_postpaid";

    // Debts
    public const string DebtNotOpen = "debt_not_open";

    // Devices
    public const string PairingCodeInvalid = "pairing_code_invalid";
    /// <summary>R-DISKLESS: wrong image key, or diskless PCs are switched off in the settings.</summary>
    public const string DisklessKeyInvalid = "diskless_key_invalid";
    public const string DeviceOffline = "device_offline";
    /// <summary>R-INSTALL-CODE (0.78): the new PC place cannot be made — its name (PC-07) is taken by another place (a console etc.).</summary>
    public const string InstallPlaceNotFound = "install_place_not_found";
    /// <summary>R-SETUP-EASY (1.18): «Настройка ПК» — this number belongs to another PC that is on line now.</summary>
    public const string PlaceNumberBusy = "place_number_busy";
    /// <summary>R-SETUP-SAFE (1.18.1): too many PCs installed without a code wait for «Настройка ПК» — set them up or remove them first.</summary>
    public const string SetupWaitingFull = "setup_waiting_full";

    // Backups
    public const string BackupFailed = "backup_failed";

    // Cloud (Phase 10)
    public const string LicenseExpired = "license_expired";
    public const string CloudLinkCodeInvalid = "cloud_link_code_invalid";
    public const string CloudUnreachable = "cloud_unreachable";
    public const string CloudAlreadyLinked = "cloud_already_linked";
    public const string CloudUrlInvalid = "cloud_url_invalid";
    public const string CloudNotLinked = "cloud_not_linked";
    public const string CloudKeyMismatch = "cloud_key_mismatch";
    /// <summary>R-PAY (0.28): online top-up is off or the Cloud cannot be reached right now.</summary>
    public const string OnlinePayUnavailable = "online_pay_unavailable";
    /// <summary>R-SHIFT-8 (0.29): another employee's shift is open (Args: name, opened at).</summary>
    public const string ShiftHeldByOther = "shift_held_by_other";
    /// <summary>R-SHIFT-8 (0.32.3): a shift is closed only by the employee who opened it or by the owner (Args: opener's name).</summary>
    public const string ShiftCloseNotYours = "shift_close_not_yours";
    /// <summary>R-PAY-8: only the owner refunds an online top-up.</summary>
    public const string OnlineRefundOwnerOnly = "online_refund_owner_only";
    public const string PackageSignatureInvalid = "package_signature_invalid";
    public const string PcLimitReached = "pc_limit_reached";

    // Phase 12
    public const string BrandingInvalid = "branding_invalid";
    public const string TelegramFailed = "telegram_failed";
    /// <summary>R-BOT: the client bot needs its own bot, not the owner's notification bot.</summary>
    public const string BotTokenInUse = "bot_token_in_use";
    /// <summary>R-APP-11 (0.43): a news picture must be PNG / JPEG / WEBP up to 1 MB; at most 20 news.</summary>
    public const string NewsImageInvalid = "news_image_invalid";
    public const string NewsFull = "news_full";
    /// <summary>R-PLAY-7 (0.54): 30 tournaments are shown already.</summary>
    public const string TournamentsFull = "tournaments_full";
    /// <summary>R-REG-1 (0.59): the owner switched off «регистрация клиентов на ПК и с телефона».</summary>
    public const string RegistrationOff = "registration_off";
    /// <summary>R-REG: the name is empty or too long.</summary>
    public const string NameInvalid = "name_invalid";
}
