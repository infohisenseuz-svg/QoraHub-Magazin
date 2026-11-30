# 0.79 — wishes of a new club (owner 2026-11-06): R-RIGHTS-SPLIT (arrival / write-off of goods, bonus + / − as own rights),
# R-POSTPAID-ROUND (the «оплата позже» total rounded), R-PC-GRACE-MIN (how long the games wait after a session).
P = {
    "Perm.shop.receive": ("Приход товара", "Mahsulot kirimi"),
    "Perm.shop.writeoff": ("Списание товара и исправление остатка", "Mahsulotni hisobdan chiqarish va qoldiqni tuzatish"),
    "Perm.clients.bonus_add": ("Начислять бонусы вручную", "Bonuslarni qo‘lda qo‘shish"),
    "Perm.clients.bonus_writeoff": ("Списывать бонусы вручную", "Bonuslarni qo‘lda ayirish"),
    "Shop.WriteOff": ("Списание товара", "Mahsulotni hisobdan chiqarish"),
    "Shop.WriteOffHint": ("Испортился, разбили, недостача — впишите «−» и сколько штук. Нашли лишнее — «+». Всё пишется в журнал.",
                          "Buzildi, sindi, kamomad — «−» va necha dona ekanini yozing. Ortiqcha topildi — «+». Hammasi jurnalga yoziladi."),
    "Shop.StockDelta": ("Списание (−) или исправление (+), шт.", "Hisobdan chiqarish (−) yoki tuzatish (+), dona"),

    "Round.Title": ("Округление «Оплаты позже»", "«Keyin to‘lash» summasini yaxlitlash"),
    "Round.Hint": ("Сумма за время гостя «Оплата позже» округляется до ближайшей: 13 400 → 13 000, 13 500 → 14 000. Товары в счёте не округляются. Поминутная с баланса — без изменений.",
                   "«Keyin to‘lash» mehmonining vaqt summasi eng yaqin songa yaxlitlanadi: 13 400 → 13 000, 13 500 → 14 000. Hisobdagi mahsulotlar yaxlitlanmaydi. Balansdan daqiqalik to‘lov o‘zgarmaydi."),
    "Round.To": ("Округлять до", "Yaxlitlash"),
    "Round.None": ("Не округлять", "Yaxlitlamaslik"),
    "Round.Sum": ("{0} сум", "{0} so‘m"),

    "Grace.Title": ("Игры ждут клиента после конца сеанса", "Seans tugagach o‘yinlar mijozni kutadi"),
    "Grace.Minutes": ("Сколько ждать, минут (0–30)", "Qancha kutish, daqiqa (0–30)"),
    "Grace.Hint": ("Сеанс закончился (время, баланс, «Выйти») — ПК блокируется, но игры и вход в аккаунты не закрываются столько минут: окна свёрнуты, звук выключен. Тот же клиент вернулся — всё на месте. Сел другой клиент или время вышло — всё закрывается и аккаунты очищаются. 0 — закрывать сразу.",
                   "Seans tugadi (vaqt, balans, «Chiqish») — kompyuter bloklanadi, lekin o‘yinlar va akkauntlar shuncha daqiqa yopilmaydi: oynalar yig‘ilgan, ovoz o‘chirilgan. O‘sha mijoz qaytdi — hammasi joyida. Boshqa mijoz o‘tirdi yoki vaqt tugadi — hammasi yopiladi va akkauntlar tozalanadi. 0 — darhol yopish."),

    # 0.80 — R-PC-SLEEP, R-BILL-PAUSE
    "Power.IdleMinutes": ("Свободный ПК через, минут (0 — ничего не делать)", "Bo‘sh kompyuter, daqiqadan keyin (0 — hech narsa qilmaslik)"),
    "Power.IdleHint": ("Считается, пока на ПК нет сессии, никто не вошёл и игры прошлого клиента уже закрыты. Выключение — не раньше 10 минут, сон — не раньше 5.",
                       "Kompyuterda seans bo‘lmasa, hech kim kirmagan va oldingi mijozning o‘yinlari yopilgan bo‘lsa hisoblanadi. O‘chirish — 10 daqiqadan oldin emas, uyqu — 5 daqiqadan oldin emas."),
    "Power.Action": ("Что делать", "Nima qilish"),
    "Power.ActionShutdown": ("Выключать", "O‘chirish"),
    "Power.ActionSleep": ("Спящий режим", "Uyqu rejimi"),
    "Power.SleepHint": ("ПК просыпается от мышки, клавиатуры или кнопки «Включить» в админке за несколько секунд. Сначала проверьте на 1–2 ПК: некоторые платы плохо просыпаются. Если Windows не даст уснуть, ПК выключится, как раньше.",
                        "Kompyuter sichqoncha, klaviatura yoki admin paneldagi «Yoqish» tugmasidan bir necha soniyada uyg‘onadi. Avval 1–2 kompyuterda tekshiring: ba’zi platalar yomon uyg‘onadi. Windows uxlashga ruxsat bermasa, kompyuter avvalgidek o‘chadi."),
    "Pause.Note": ("Начисление остановлено, пока открыто это окно (до 10 минут). Закроете без оплаты — время пойдёт дальше, минуты паузы не считаются.",
                   "Bu oyna ochiq turganda hisoblash to‘xtatilgan (10 daqiqagacha). To‘lovsiz yopsangiz — vaqt davom etadi, pauza daqiqalari hisoblanmaydi."),
    # 0.81 — R-PC-TWEAKS
    "Tweaks.Title": ("Что игрок может менять на ПК", "O‘yinchi kompyuterda nimani o‘zgartira oladi"),
    "Tweaks.Mouse": ("Скорость мыши (ползунок в нижней панели)", "Sichqoncha tezligi (pastki paneldagi surgich)"),
    "Tweaks.MouseHint": ("Меняется скорость указателя Windows. После сеанса возвращается клубная. В CS2, Valorant, Dota 2 чувствительность ставится в настройках самой игры.",
                         "Windows ko‘rsatkich tezligi o‘zgaradi. Seansdan keyin klubniki qaytadi. CS2, Valorant, Dota 2 da sezgirlik o‘yinning o‘z sozlamalarida o‘rnatiladi."),
    "Tweaks.Nvidia": ("Панель управления NVIDIA (кнопка в нижней панели)", "NVIDIA boshqaruv paneli (pastki paneldagi tugma)"),
    "Tweaks.NvidiaHint": ("Только на ПК с видеокартой NVIDIA. Что игрок поменяет в панели (цвета, разрешение, частота), останется и для следующего игрока — сбросить нельзя.",
                          "Faqat NVIDIA videokartali kompyuterlarda. O‘yinchi panelda o‘zgartirgan narsa (ranglar, o‘lcham, chastota) keyingi o‘yinchi uchun ham qoladi — qaytarib bo‘lmaydi."),
}
