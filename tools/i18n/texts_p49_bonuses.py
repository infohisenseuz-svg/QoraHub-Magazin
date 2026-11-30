# 0.49.5: R-BONUS-LIST — Отчёты → «Бонусы»: every bonus of the period, by the system or by a person.
P = {
    "Reports.Tab.Bonuses": ("Бонусы", "Bonuslar"),
    "Bonus.Filter.All": ("Все", "Hammasi"),
    "Bonus.Filter.Auto": ("Авто", "Avto"),
    "Bonus.Filter.Manual": ("Вручную", "Qo‘lda"),
    "Bonus.Kind.Auto": ("Авто", "Avto"),
    "Bonus.Kind.Manual": ("Вручную", "Qo‘lda"),
    "Bonus.Source.Registration": ("За регистрацию", "Ro‘yxatdan o‘tgani uchun"),
    "Bonus.Source.TopUpPercent": ("% от пополнения", "To‘ldirishdan %"),
    "Bonus.Source.Visits": ("За визиты", "Tashriflar uchun"),
    "Bonus.Source.Care": ("Акция", "Aksiya"),
    "Bonus.Source.Reversal": ("Отмена пополнения", "To‘ldirish bekor qilindi"),
    "Bonus.Source.Import": ("Перенос клиентов", "Mijozlarni ko‘chirish"),
    "Bonus.Source.Manual": ("Сотрудник", "Xodim"),
    "Bonus.Source.Other": ("Другое", "Boshqa"),
    "Bonus.AutoGiven": ("Начислено автоматически", "Avtomatik qo‘shildi"),
    "Bonus.ManualGiven": ("Начислено вручную", "Qo‘lda qo‘shildi"),
    "Bonus.Taken": ("Снято", "Olib tashlandi"),
    "Bonus.Count": ("{0} шт.", "{0} ta"),
    "Bonus.From": ("Откуда", "Qayerdan"),
    "Bonus.Who": ("Кто", "Kim"),
    "Bonus.System": ("система", "tizim"),
    "Bonus.Reversed": ("отменён", "bekor qilingan"),
    "Bonus.None": ("За этот период бонусов не было.", "Bu davrda bonuslar bo‘lmagan."),
    "Bonus.TooMany": ("Показаны последние {0}. Выберите период короче.", "Oxirgi {0} tasi ko‘rsatilgan. Qisqaroq davrni tanlang."),
}
DYN = ["Reports.Tab.Bonuses"] + [f"Bonus.Filter.{x}" for x in ["All", "Auto", "Manual"]] \
    + [f"Bonus.Kind.{x}" for x in ["Auto", "Manual"]] \
    + [f"Bonus.Source.{x}" for x in ["Registration", "TopUpPercent", "Visits", "Care", "Reversal", "Import", "Manual", "Other"]]
