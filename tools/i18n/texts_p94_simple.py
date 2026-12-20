# 0.94 — R-SIMPLE (owner 2026-11-12 «упростить, не урезая»): one name for one thing, the shift window, bonuses on one page, hints
P = {
    # R-SIMPLE-1/2: «Как платили» and what each total means
    "Reports.ExpensesTaken": ("Расходы (уже вычтены)", "Xarajatlar (ayirilgan)"),
    "Reports.CameHint": ("«Пришло» — все деньги клиентов: наличные, карта, Payme, Paynet, после расходов. Это выручка без оплат с баланса, плюс пополнения балансов.",
                         "«Tushdi» — mijozlarning barcha pullari: naqd, karta, Payme, Paynet, xarajatlardan keyin. Bu balansdan to‘lovlarsiz tushum va balans to‘ldirishlari."),
    "Reports.RevenueHint": ("игра и магазин, включая оплату с баланса; пополнения сюда не входят", "o‘yin va do‘kon, balansdan to‘lov bilan; to‘ldirishlar kirmaydi"),
    "Reports.TopUpsHint": ("наличные, карта, Payme, Paynet", "naqd, karta, Payme, Paynet"),
    # R-SIMPLE-3: the window «Откройте смену»
    "Gate.Title": ("Откройте смену", "Smenani oching"),
    "Gate.Sub": ("Деньги принимаются только в открытую смену. После открытия действие продолжится само.", "Pul faqat ochiq smenada qabul qilinadi. Smena ochilgach, amal o‘zi davom etadi."),
    "Gate.Hint": ("Смена не открыта — при нажатии откроется окно смены", "Smena ochilmagan — bosilganda smena oynasi ochiladi"),
    # R-SIMPLE-4: «Касса» with no shift open
    "Cash.LastShift": ("Прошлая смена", "Oldingi smena"),
    "Cash.LastShiftWho": ("Открыл {1} {0} · закрыл {3} {2}", "{0} da {1} ochdi · {2} da {3} yopdi"),
    "Cash.AllOps": ("Все операции → Отчёты", "Barcha operatsiyalar → Hisobotlar"),
}
P.update({
    # R-SIMPLE-6: «Оплата позже» = the per-minute rate paid after the game — one name everywhere
    "Badge.PayLater": ("Поминутно, после игры", "Daqiqabay, o‘yindan keyin"),
    "Status.PayLater": ("Поминутно, после игры", "Daqiqabay, o‘yindan keyin"),
    "Places.Filter.PayLater": ("Поминутно, после игры", "Daqiqabay, o‘yindan keyin"),
    "Places46.Filter.PayLater": ("Поминутно, после игры", "Daqiqabay, o‘yindan keyin"),
    "Places.ModePostpaid": ("Поминутно — оплата после игры", "Daqiqabay — o‘yindan keyin to‘lash"),
    "PlaceAction.StartPostpaid": ("Поминутно — оплата после игры", "Daqiqabay — o‘yindan keyin to‘lash"),
    "Places.StartPostpaid": ("Запустить поминутно (оплата после игры)", "Daqiqabay boshlash (o‘yindan keyin to‘lash)"),
    "Pay.PayLater": ("После игры", "O‘yindan keyin"),
    "Perm.sessions.pay_later": ("Поминутно с оплатой после игры", "Daqiqabay, o‘yindan keyin to‘lash"),
    "Reports.PostpaidSessions": ("Сессий «поминутно, после игры»", "«Daqiqabay, o‘yindan keyin» seanslari"),
    "Multi.HintPostpaid": ("поминутно, после игры · {0} игры", "daqiqabay, o‘yindan keyin · {0} o‘yin"),
    "Shop.TabField": ("В счёт ПК (поминутно, оплата после игры)", "Kompyuter hisobiga (daqiqabay, o‘yindan keyin)"),
    "Shop.TabNoGuests": ("сейчас никто не играет поминутно с оплатой после игры", "hozir hech kim daqiqabay, o‘yindan keyin to‘lab o‘ynamayapti"),
    "Error.guest_contact_required": ("Для игры поминутно с оплатой после игры укажите имя или телефон гостя.", "Daqiqabay, o‘yindan keyin to‘lash uchun mehmonning ismi yoki telefonini kiriting."),
    "Error.postpaid_finish_required": ("Это сессия «поминутно, после игры» — завершите её с расчётом.", "Bu «daqiqabay, o‘yindan keyin» seansi — hisob-kitob bilan yakunlang."),
    "Error.postpaid_guests_only": ("Оплата после игры — только для гостей. Клиент с аккаунтом играет поминутно с баланса.", "O‘yindan keyin to‘lash — faqat mehmonlar uchun. Akkaunti bor mijoz balansdan daqiqabay o‘ynaydi."),
    "Error.session_is_postpaid": ("Сессию «поминутно, после игры» нельзя продлить — время и так идёт.", "«Daqiqabay, o‘yindan keyin» seansini uzaytirib bo‘lmaydi — vaqt baribir o‘tmoqda."),
    "Error.tab_postpaid_only": ("В счёт можно добавить товар только гостю, который играет поминутно с оплатой после игры.", "Hisobga mahsulotni faqat daqiqabay, o‘yindan keyin to‘lab o‘ynayotgan mehmonga qo‘shish mumkin."),
    "Round.Title": ("Округление «поминутно, после игры»", "«Daqiqabay, o‘yindan keyin» summasini yaxlitlash"),
    "Round.Hint": ("Сумма за время гостя, который платит после игры, округляется до ближайшей: 13 400 → 13 000, 13 500 → 14 000. Товары в счёте не округляются. Поминутная с баланса — без изменений.",
                   "O‘yindan keyin to‘laydigan mehmonning vaqt summasi eng yaqin songa yaxlitlanadi: 13 400 → 13 000, 13 500 → 14 000. Hisobdagi mahsulotlar yaxlitlanmaydi. Balansdan daqiqalik to‘lov o‘zgarmaydi."),
    "Tariffs.NoPerMinuteText": ("Без него нельзя запускать сессии «поминутно, после игры». Можно задать свою цену для каждой зоны.", "Usiz «daqiqabay, o‘yindan keyin» seanslarini boshlab bo‘lmaydi. Har bir zona uchun o‘z narxini berish mumkin."),
    "Tariffs.PerMinuteHint": ("Это {0} сум за час. По нему играют с баланса и гости с оплатой после игры.", "Bu soatiga {0} so‘m. Balansdan va o‘yindan keyin to‘laydigan mehmonlar shu bo‘yicha o‘ynaydi."),
    "Cash.Debts": ("Долги (не оплатили после игры)", "Qarzlar (o‘yindan keyin to‘lanmagan)"),

    # R-SIMPLE-7: one word «сессия» in the admin panel
    "Multi.Session": ("Сессия", "Seans"),
    "Group.Open": ("Запустить сессию", "Seansni boshlash"),
    "Group.Title": ("Сессия на выбранных ПК ({0})", "Tanlangan kompyuterlarda seans ({0})"),
    "Multi.FinishHint": ("После «Рассчитать» сессии на этих ПК закончатся. Уже оплаченный тариф просто завершится — денег не берём.", "«Hisob-kitob»dan keyin bu kompyuterlardagi seanslar tugaydi. Oldindan to‘langan tarif shunchaki yakunlanadi — pul olinmaydi."),
    "Grace.Title": ("Игры ждут клиента после конца сессии", "Seans tugagach o‘yinlar mijozni kutadi"),
    "Grace.Hint": ("Сессия закончилась (время, баланс, «Выйти») — ПК блокируется, но игры и вход в аккаунты не закрываются столько минут: окна свёрнуты, звук выключен. Тот же клиент вернулся — всё на месте. Сел другой клиент или время вышло — всё закрывается и аккаунты очищаются. 0 — закрывать сразу.",
                   "Seans tugadi (vaqt, balans, «Chiqish») — kompyuter bloklanadi, lekin o‘yinlar va akkauntlar shuncha daqiqa yopilmaydi: oynalar yig‘ilgan, ovoz o‘chirilgan. O‘sha mijoz qaytdi — hammasi joyida. Boshqa mijoz o‘tirdi yoki vaqt tugadi — hammasi yopiladi va akkauntlar tozalanadi. 0 — darhol yopish."),
    "GameAcc.Hint": ("Гость нажимает «Открыть» на игре — ПК сам получает свободный аккаунт клуба с этой игрой, входит в Steam и запускает игру. Когда на ПК 3 минуты нет сессии, аккаунт снова свободен, а ПК выходит из Steam.",
                     "Mehmon o‘yinda «Ochish» ni bosadi — kompyuter o‘zi shu o‘yin bor bo‘sh klub akkauntini oladi, Steam ga kiradi va o‘yinni ishga tushiradi. Kompyuterda 3 daqiqa seans bo‘lmasa, akkaunt yana bo‘sh, kompyuter esa Steam dan chiqadi."),
    "Error.server_update_busy": ("Сейчас нельзя: в клубе идёт сессия или обновление уже запущено.", "Hozir mumkin emas: klubda seans ketmoqda yoki yangilanish allaqachon boshlangan."),
    "ServerUpd.Ready": ("Версия {0} скачана и проверена. Установится сама, как только в клубе не будет сессий.", "{0} versiyasi yuklandi va tekshirildi. Klubda seanslar qolmasi bilan o‘zi o‘rnatiladi."),
    "ServerUpd.Hint": ("Новая версия сервера приходит из облака QoraHub и ставится сама сразу, как только в клубе нет ни одной сессии. Перед заменой делается копия базы. Если новая версия не заработала за 15 минут, сервер сам возвращает прежнюю версию и базу. Админка и ПК на это время (1–3 минуты) теряют связь с сервером.",
                       "Serverning yangi versiyasi QoraHub bulutidan keladi va klubda birorta seans qolmasi bilan o‘zi o‘rnatiladi. Almashtirishdan oldin baza nusxasi olinadi. Yangi versiya 15 daqiqada ishlamasa, server o‘zi oldingi versiya va bazani qaytaradi. Bu vaqtda (1–3 daqiqa) admin panel va kompyuterlar server bilan aloqani yo‘qotadi."),
    "Tweaks.MouseHint": ("Меняется скорость указателя Windows. После сессии возвращается клубная. В CS2, Valorant, Dota 2 чувствительность ставится в настройках самой игры.", "Windows ko‘rsatkich tezligi o‘zgaradi. Seansdan keyin klubniki qaytadi. CS2, Valorant, Dota 2 da sezgirlik o‘yinning o‘z sozlamalarida o‘rnatiladi."),
    "Updates.RollBackHint": ("Если с новой версией что-то не так — все ПК вернутся на прошлую рабочую (занятые — после сессии).", "Yangi versiyada muammo bo‘lsa — barcha kompyuterlar oldingi ishlaydigan versiyaga qaytadi (band bo‘lganlari — seansdan keyin)."),

    # R-SIMPLE-9: one name for one indicator
    "Places46.Filter.Soon": ("Скоро освободятся", "Tez orada bo‘shaydi"),
    "Top.Alerts": ("Нужно сейчас", "Hozir kerak"),
    "Dashboard.Attention": ("Нужно сейчас", "Hozir kerak"),
    "Phone.Hint": ("Выручка сегодня, зал, «Нужно сейчас» и смена — на телефоне, как приложение. Работает в Wi-Fi клуба.", "Bugungi tushum, zal, «Hozir kerak» va smena — telefonda, ilova kabi. Klub Wi-Fi tarmog‘ida ishlaydi."),

    # R-SIMPLE-10: settings names that say what is inside
    "Settings.Section.Telegram": ("Уведомления мне в Telegram", "Menga Telegram xabarlari"),
    "Settings.Section.Phone": ("Админка на телефоне", "Telefonda admin panel"),
    "Settings.Section.Updates": ("Обновления QoraHub", "QoraHub yangilanishlari"),
    "Settings.Section.Rules": ("Брони и касса", "Bronlar va kassa"),

    # R-SIMPLE-11: what each look-alike right allows
    "PermHint.sessions.cancel": ("Отмена ошибочного запуска в окне ПК: деньги за сессию возвращаются.", "Kompyuter oynasida xato boshlashni bekor qilish: seans puli qaytariladi."),
    "PermHint.finance.refund": ("Сторно в «Кассе» (ошибочное пополнение или расход) и возврат продажи в магазине.", "«Kassa»da storno (xato to‘ldirish yoki xarajat) va do‘konda sotuvni qaytarish."),
    "PermHint.finance.adjust": ("Списать долг клиента, если он его не оплатит.", "Mijoz to‘lamasa, qarzini hisobdan chiqarish."),
    "PermHint.finance.view": ("Выручка и деньги смены в «Кассе» и сверху экрана.", "«Kassa»da va ekran tepasida smena tushumi va pullari."),

    # R-SIMPLE-12: «Бонусы и скидки» — one page with tabs
    "Bonus.Title": ("Бонусы и скидки", "Bonuslar va chegirmalar"),
    "Care.Title": ("Бонусы и скидки", "Bonuslar va chegirmalar"),
    "Care.Sub": ("Все бонусы и скидки клуба в одном месте. Бонусы начисляются сами.", "Klubning barcha bonus va chegirmalari bir joyda. Bonuslar o‘zi beriladi."),
    "Bonus.Tab.Bonus": ("Бонусы и задания", "Bonuslar va topshiriqlar"),
    "Bonus.Tab.Levels": ("Уровни и визиты", "Darajalar va tashriflar"),
    "Bonus.Tab.Promo": ("Скидки и акции", "Chegirmalar va aksiyalar"),
    "Bonus.Moved": ("Бонусы, уровни клиентов и скидки теперь на одной странице:", "Bonuslar, mijoz darajalari va chegirmalar endi bitta sahifada:"),

    # R-SIMPLE-13: on/off by a switch, not by 0
    "Bonus.EnterAmount": ("Включено, но сумма 0 — впишите, сколько бонусов давать.", "Yoqilgan, lekin summa 0 — qancha bonus berishni yozing."),
    "Bonus.EnterPercent": ("Включено, но скидка 0 % — впишите процент.", "Yoqilgan, lekin chegirma 0 % — foizni yozing."),
    "Care.ReferralHint": ("У каждого клиента свой код (в «Профиле» на ПК и в боте). Друг называет его администратору при регистрации. После первого пополнения друга от указанной суммы оба получают бонусы.", "Har bir mijozning o‘z kodi bor (kompyuterdagi «Profil»da va botda). Do‘st ro‘yxatdan o‘tishda uni administratorga aytadi. Do‘stning ko‘rsatilgan summadan birinchi to‘ldirishidan keyin ikkalasi bonus oladi."),
    "Care.BirthdayHint": ("Дата рождения — в карточке клиента. В день рождения бонусы начисляются сами, на ПК и в боте — поздравление. Раз в год. Дата должна быть указана минимум за 30 дней.", "Tug‘ilgan sana — mijoz kartasida. Tug‘ilgan kunda bonus o‘zi beriladi, kompyuterda va botda — tabrik. Yilda bir marta. Sana kamida 30 kun oldin kiritilgan bo‘lishi kerak."),
    "Promo.GroupHint": ("Только для «Группового запуска» администратором. Не складывается с акциями и уровнями — берётся самая выгодная скидка.", "Faqat administratorning «Guruh bilan ishga tushirish» uchun. Aksiya va darajalar bilan qo‘shilmaydi — eng foydalisi olinadi."),
})
DYN = ["PermHint.sessions.cancel", "PermHint.finance.refund", "PermHint.finance.adjust", "PermHint.finance.view", "Bonus.Tab.Bonus"]
P.update({
    "Common.More": ("Ещё", "Yana"),
    # R-SIMPLE-17: search in Settings — the words a person may type for each section
    "Settings.Search": ("Поиск в настройках…", "Sozlamalarda qidirish…"),
    "Settings.SearchNone": ("Ничего не найдено", "Hech narsa topilmadi"),
    "Settings.Keys.Bonus": ("бонус бонусы скидка скидки акция акции уровень уровни лояльность визит день рождения приведи друга bonus chegirma aksiya daraja", "bonus bonuslar chegirma aksiya daraja tashrif tug‘ilgan kun бонус скидка"),
    "Settings.Keys.Club": ("название клуба валюта часовой пояс начало рабочего дня время", "klub nomi valyuta vaqt mintaqasi ish kuni"),
    "Settings.Keys.Look": ("цвет оформление тема логотип вид", "rang ko‘rinish mavzu logotip"),
    "Settings.Keys.Places": ("места зоны пк компьютеры зал номер цена зоны", "joylar zonalar kompyuterlar zal raqam"),
    "Settings.Keys.Rules": ("брони бронь не пришёл касса купюры округление регистрация клиентов самостоятельно", "bron kassa kupyura yaxlitlash ro‘yxatdan o‘tish"),
    "Settings.Keys.Expenses": ("расходы категории расходов коммунальные зарплата аренда", "xarajatlar toifalar"),
    "Settings.Keys.Agents": ("агент агенты подключить пк код установки связь", "agent ulash o‘rnatish kodi aloqa"),
    "Settings.Keys.Diskless": ("бездисковые сеть образ загрузка по сети", "disksiz tarmoq obraz"),
    "Settings.Keys.Updates": ("обновление обновления версия сервер откат", "yangilanish versiya server orqaga qaytarish"),
    "Settings.Keys.Screen": ("экран фон заставка обои картинка блокировки", "ekran fon rasm bloklash"),
    "Settings.Keys.Security": ("защита флешки usb диспетчер задач запрет программы диски", "himoya fleshka usb dispetcher taqiq dasturlar disklar"),
    "Settings.Keys.Power": ("электричество свет выключение пк ночью простой энергия", "elektr chiroq o‘chirish quvvat"),
    "Settings.Keys.Tv": ("телевизор телевизоры консоль ps5 playstation xbox", "televizor konsol ps5"),
    "Settings.Keys.NightUpdate": ("игры steam ночью обновление игр", "o‘yinlar steam tunda yangilash"),
    "Settings.Keys.ClientBot": ("бот для клиентов telegram клиенты баланс бронь", "mijozlar boti telegram balans bron"),
    "Settings.Keys.PlayerApp": ("приложение игроки телефон qorahub app", "ilova o‘yinchilar telefon"),
    "Settings.Keys.Telegram": ("уведомления telegram бот вызов админа chat id сообщения", "xabarnomalar telegram bot chat id"),
    "Settings.Keys.Phone": ("телефон мобильный админка на телефоне wi-fi", "telefon mobil admin panel wi-fi"),
    "Settings.Keys.TechPin": ("технический pin пин пароль выход в windows администратор пк", "texnik pin parol windows ga chiqish"),
    "Settings.Keys.Backup": ("резервные копии копия восстановление база данных", "zaxira nusxa tiklash baza"),
    "Settings.Keys.Cloud": ("облако qorahub.uz подписка синхронизация интернет", "bulut qorahub.uz obuna sinxronlash"),
    "Settings.Keys.Loyalty": ("уровни лояльность", "darajalar sodiqlik"),
})
DYN += ["Settings.Keys." + s for s in ["Club", "Look", "Places", "Rules", "Expenses", "Agents", "Diskless", "Updates", "Screen", "Security", "Power", "Tv", "NightUpdate", "ClientBot", "PlayerApp", "Telegram", "Phone", "TechPin", "Backup", "Cloud", "Loyalty"]]
P.update({
    # R-SIMPLE-14: unsaved changes
    "Unsaved.Text": ("Есть несохранённые изменения", "Saqlanmagan o‘zgarishlar bor"),
    "Unsaved.Leave": ("Изменения не сохранены. Уйти без сохранения?", "O‘zgarishlar saqlanmagan. Saqlamasdan chiqasizmi?"),
})
P.update({
    "Staff46.Hours": ("часов за месяц", "oy davomida soat"),
    # the password on opening a shift stays (R-SHIFT-9) — now it says why
    "Shift.NotOpenText": ("Чтобы запускать сессии и принимать деньги, откройте смену. Пароль — ваш, чтобы смена открылась именно на вас.", "Seanslarni boshlash va pul qabul qilish uchun smenani oching. Parol — sizniki, smena aynan sizga ochilishi uchun."),
})
P.update({
    "Tariff.PerMinute": ("Поминутно", "Daqiqabay"),
    "Tariff.PerMin": ("сум/мин", "so‘m/daq"),
})
