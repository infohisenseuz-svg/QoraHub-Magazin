# 0.68 — R-ADMIN-COLOR: the club chooses the main colour of its admin panel (Настройки → Оформление)
P = {
    "Settings.Section.Look": ("Оформление", "Bezak"),
    "Look.Title": ("Цвет админки", "Admin panel rangi"),
    "Look.Hint": ("Главный цвет кнопок, меню и выделений. Он будет у всех сотрудников клуба — и в тёмной, и в светлой теме.",
                  "Tugmalar, menyu va belgilashlarning asosiy rangi. U klubning barcha xodimlarida bo‘ladi — qorong‘i va yorug‘ mavzuda ham."),
    "Look.Own": ("Свой цвет", "O‘z rangingiz"),
    "Look.Preview": ("Так это будет выглядеть", "Mana shunday ko‘rinadi"),
    "Look.Reset": ("Вернуть стандартный", "Standartga qaytarish"),
    "Look.BadColor": ("Цвет записывается так: # и 6 знаков, например #2563eb.", "Rang shunday yoziladi: # va 6 belgi, masalan #2563eb."),
    "Look.ScreenNote": ("Цвет экрана на игровых ПК меняется отдельно: «Экран ПК» → «Цвет клуба».",
                        "O‘yin kompyuterlari ekranining rangi alohida o‘zgartiriladi: «Kompyuter ekrani» → «Klub rangi»."),
    "Look.Color.Purple": ("Фиолетовый", "Binafsha"),
    "Look.Color.Blue": ("Синий", "Ko‘k"),
    "Look.Color.Cyan": ("Бирюзовый", "Feruza"),
    "Look.Color.Indigo": ("Индиго", "Indigo"),
    "Look.Color.Orange": ("Оранжевый", "To‘q sariq"),
    "Look.Color.Graphite": ("Графит", "Grafit"),
    "Look.Color.Pink": ("Розовый", "Pushti"),
    "Look.Color.Gold": ("Золотой", "Oltin"),
}
DYN = [k for k in P if k.startswith("Look.Color.")]
