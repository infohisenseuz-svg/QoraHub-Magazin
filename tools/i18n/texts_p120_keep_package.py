# 1.2.0 R-SES-KEEP: a package that does not end when the client signs out (owner 2026-11-18: «купил в 10:00 закончится в 13:00
# но даже при выходе с аккаунта время не сгорит а останется до 13:00»).
P = {
    "Tariffs.Keep": ("Не заканчивать при выходе", "Chiqqanda tugatmaslik"),
    "Tariffs.KeepHint": (
        "Клиент купил в 10:00 пакет на 3 часа — он действует до 13:00 по часам. Вышел из аккаунта — ПК освобождается, время не сгорает, но идёт. Вернулся до 13:00 — входит на любой свободный ПК той же зоны и играет дальше.",
        "Mijoz 10:00 da 3 soatlik paket oldi — u soat bo‘yicha 13:00 gacha amal qiladi. Akkauntdan chiqdi — kompyuter bo‘shaydi, vaqt kuymaydi, lekin o‘tib turadi. 13:00 gacha qaytsa — shu zonadagi istalgan bo‘sh kompyuterga kirib, o‘ynashda davom etadi."),
    "Tariffs.KeepPill": ("Не сгорает при выходе", "Chiqqanda kuymaydi"),
    "Away.Title": ("Отошли с пакетом", "Paket bilan chiqib ketganlar"),
    "Away.Hint": ("Время идёт. Клиент входит на любой свободный ПК своей зоны.", "Vaqt o‘tmoqda. Mijoz o‘z zonasidagi istalgan bo‘sh kompyuterga kiradi."),
    "Away.Until": ("до {0}", "{0} gacha"),
    "Away.End": ("Завершить", "Tugatish"),
    "Error.package_other_zone": ("Пакет клиента до {1} — для зоны «{0}». Войдите на свободный ПК этой зоны.",
                                 "Mijoz paketi {1} gacha — «{0}» zonasi uchun. Shu zonadagi bo‘sh kompyuterga kiring."),
}
