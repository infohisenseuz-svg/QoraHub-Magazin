# 1.13 R-REST-13: остальные страницы по разбору (owner 2026-11-22 «делай обновление»)
P = {
    # Отчёты
    "Rest13.Thousand": ("{0} тыс", "{0} ming"),
    "Reports.Live.Came": ("пришло денег", "tushgan pul"),
    "Rest13.AllBonuses": ("Все бонусы", "Barcha bonuslar"),
    "Bonus.Taken": ("Списано", "Ayirildi"),
    "Rest13.CameCash": ("Пришло наличными", "Naqd tushdi"),
    "Rest13.CameCard": ("Пришло картой", "Karta bilan tushdi"),
    "Rest13.ShiftsHint": ("«Пришло наличными» и «картой» — все деньги смены, вместе с пополнениями баланса. «Выручка» — только игра и магазин, поэтому наличных может быть больше выручки.",
                          "«Naqd» va «karta» — smenaning barcha pullari, balans to‘ldirishlari bilan. «Tushum» — faqat o‘yin va do‘kon, shuning uchun naqd pul tushumdan ko‘p bo‘lishi mumkin."),
    "Export.Excel": ("Отчёт в Excel", "Hisobot Excelda"),
    "Export.Operations": ("Все операции в Excel", "Barcha operatsiyalar Excelda"),
}
P.update({
    # Сотрудники
    "Rest13.ShiftTooLong": ("Смена идёт {0} ч — похоже, её забыли закрыть", "Smena {0} soatdan beri davom etmoqda — yopish esdan chiqqanga o‘xshaydi"),
    "Rest13.MoreProblems": ("И ещё {0} — в «Отчёты» → «Смены»", "Yana {0} ta — «Hisobotlar» → «Smenalar»da"),
})
P.update({
    # Роли
    "Rest13.RoleDeleteAsk": ("Удалить роль «{0}»? Роль, у которой есть сотрудники, удалить нельзя.", "«{0}» roli o‘chirilsinmi? Xodimlari bor rolni o‘chirib bo‘lmaydi."),
})
P.update({
    # Зарплата
    "Rest13.PickEmployee": ("Выберите сотрудника", "Xodimni tanlang"),
    "Rest13.EnterSum": ("Впишите сумму", "Summani yozing"),
    "Rest13.AdjDeleteAsk": ("Удалить эту запись? Сумма к выплате изменится.", "Bu yozuv o‘chirilsinmi? To‘lanadigan summa o‘zgaradi."),
})
P.update({
    # Тарифы
    "Rest13.WindowHour": ("если сидеть все {0}", "butun {0} o‘tirilsa"),
})
P.update({
    # Бонусы и скидки
    "Rest13.QuestNew": ("Новое задание для клиентов", "Mijozlar uchun yangi topshiriq"),
    "Rest13.SaveScope": ("Эта кнопка сохраняет задания и программы ниже. Бонусы за регистрацию и пополнение — своей кнопкой вверху.",
                         "Bu tugma pastdagi topshiriq va dasturlarni saqlaydi. Ro‘yxatdan o‘tish va to‘ldirish bonuslari — yuqoridagi o‘z tugmasi bilan."),
    "Rest13.SaveBonusRules": ("Сохранить бонусы", "Bonuslarni saqlash"),
    "Rest13.OwnSave": ("Этот блок сохраняется своей кнопкой ниже.", "Bu blok pastdagi o‘z tugmasi bilan saqlanadi."),
})
P.update({
    # Настройки
    "Rest13.PickFile": ("Выбрать файл", "Faylni tanlash"),
    "Rest13.NoFile": ("Файл не выбран", "Fayl tanlanmagan"),
    "Rest13.Files": ("Файлов: {0}", "Fayllar: {0}"),
    "Rest13.AddPictures": ("Добавить картинки", "Rasmlar qo‘shish"),
    "Rest13.DatePlaceholder": ("дд.мм.гггг", "kk.oo.yyyy"),
    "Rest13.Calendar": ("Календарь", "Kalendar"),
    "Rest13.ZoneDeleteAsk": ("Удалить зону «{0}»? ПК этой зоны останутся, но без зоны.", "«{0}» zonasi o‘chirilsinmi? Bu zonadagi kompyuterlar qoladi, lekin zonasiz."),
    "Rest13.CategoryDeleteAsk": ("Удалить категорию «{0}»? Старые расходы останутся в отчётах.", "«{0}» toifasi o‘chirilsinmi? Eski xarajatlar hisobotlarda qoladi."),
    "Rest13.SampleButton": ("Кнопка", "Tugma"),
    "Settings.Section.Rules": ("Брони, касса, регистрация", "Bronlar, kassa, ro‘yxatdan o‘tish"),
    "Settings.AddPcs": ("Сколько ПК добавить (будут PC-01, PC-02 …)", "Nechta kompyuter qo‘shish (PC-01, PC-02 … bo‘ladi)"),
    "Settings.AddPcsButton": ("Добавить ПК", "Kompyuter qo‘shish"),
    "Rest13.PcsUnit": ("ПК", "ta"),
    "Rest13.DrivesExample": ("например: C D", "masalan: C D"),
    "Rest13.Section": ("Раздел настроек", "Sozlamalar bo‘limi"),
})
P.update({
    "Rest13.EnterReason": ("Впишите причину", "Sababini yozing"),
})
