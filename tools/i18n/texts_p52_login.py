# 0.52 / 0.53: the club login window — phone and password, no list of the staff and no PIN pad (R-STAFF-1).
# The employee's «PIN» is a password since 0.53 (an old 6-digit PIN keeps working as the password).
P = {
    "Login.EnterLogin": ("Введите телефон и пароль", "Telefon va parolni kiriting"),
    "Login.Login": ("Телефон", "Telefon"),
    "Login.LoginHint": ("Сотрудник без телефона входит по имени.", "Telefoni yo‘q xodim ismi bilan kiradi."),
    "Error.invalid_login": ("Неверный телефон или пароль.", "Telefon yoki parol noto‘g‘ri."),
    "Error.login_ambiguous": ("Несколько сотрудников с таким именем. Войдите по телефону (владелец указывает его в «Сотрудники»).", "Bu ismli xodimlar bir nechta. Telefon bilan kiring (egasi uni «Xodimlar» bo‘limida kiritadi)."),
    "Staff.Phone": ("Телефон для входа", "Kirish uchun telefon"),
    "Staff.PhoneHint": ("Сотрудник входит по этому телефону и своему паролю.", "Xodim shu telefon va o‘z paroli bilan kiradi."),
    "Staff.PhoneSaved": ("Телефон сохранён.", "Telefon saqlandi."),
    # PIN → password (staff only; the PCs' technical PIN stays a PIN)
    "ChangePin.Current": ("Текущий пароль", "Joriy parol"),
    "ChangePin.Intro": ("Придумайте свой пароль — не меньше 4 символов. Можно оставить тот же, что выдал владелец.", "O‘z parolingizni o‘ylab toping — kamida 4 belgi. Egasi bergan parolni qoldirish mumkin."),
    "ChangePin.New": ("Новый пароль", "Yangi parol"),
    "ChangePin.Submit": ("Сохранить пароль", "Parolni saqlash"),
    "ChangePin.Title": ("Смена пароля", "Parolni almashtirish"),
    "Common.Pin": ("Пароль", "Parol"),
    "Common.Pin6": ("Пароль (от 4 символов)", "Parol (kamida 4 belgi)"),
    "Common.PinConfirm": ("Повторите пароль", "Parolni takrorlang"),
    "Error.invalid_pin": ("Неверный пароль.", "Parol noto‘g‘ri."),
    "Error.pin_change_required": ("Сначала смените временный пароль.", "Avval vaqtinchalik parolni almashtiring."),
    "Error.pin_confirmation_mismatch": ("Пароль и подтверждение не совпадают.", "Parol va tasdiq mos emas."),
    "Error.pin_format": ("Пароль — от 4 до 100 символов.", "Parol — 4 dan 100 gacha belgi."),
    "Phone.Step3": ("Войдите своим телефоном и паролем.", "Telefon va parolingiz bilan kiring."),
    "Shift.PinRequired": ("Введите свой пароль, чтобы открыть смену.", "Smenani ochish uchun parolingizni kiriting."),
    "Shift.YourPin": ("Ваш пароль", "Parolingiz"),
    "Staff.AwaitingPinChange": ("Ждёт смены пароля", "Parol almashtirilishini kutmoqda"),
    "Staff.CreatedNotice": ("Сотрудник {0} создан. Временный пароль: {1}. Передайте его сотруднику — при первом входе он сменит пароль.", "{0} xodimi yaratildi. Vaqtinchalik parol: {1}. Uni xodimga bering — birinchi kirishda u parolni almashtiradi."),
    "Staff.EditSub": ("Роль, телефон, пароль и доступ сотрудника", "Xodimning roli, telefoni, paroli va kirishi"),
    "Staff.PinResetNotice": ("Новый временный пароль для {0}: {1}", "{0} uchun yangi vaqtinchalik parol: {1}"),
    "Staff.PinTitle": ("Пароль", "Parol"),
    "Staff.ResetPin": ("Новый пароль", "Yangi parol"),
    "Staff.ResetPinFor": ("Новый пароль: {0}", "Yangi parol: {0}"),
    "Staff.TempPin": ("Временный пароль", "Vaqtinchalik parol"),
}
DYN = ["Error.invalid_login", "Error.login_ambiguous"]
P["Staff.PhoneRequired"] = ("Укажите телефон — по нему сотрудник будет входить.", "Telefonni kiriting — xodim u bilan kiradi.")
P["Staff.CloudPassword"] = ("пароль с qorahub.uz", "parol qorahub.uz dan")
P["Settings.TechPinConfirm"] = ("Повторите PIN", "PIN ni takrorlang")
