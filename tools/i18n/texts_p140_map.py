# 1.4.0 R-MAP-OBJ: walls, entrance, bar, WC… on the hall map (owner 2026-11-20: «нужно сделать так чтоб можно было добавлять
# стены бар вход туалет и т.п.», «в точности как в смартшелл»).
P = {
    "MapObj.Places": ("Места", "Joylar"),
    "MapObj.Kind.Wall": ("Стена", "Devor"),
    "MapObj.Kind.Window": ("Окно", "Deraza"),
    "MapObj.Kind.Entrance": ("Вход", "Kirish"),
    "MapObj.Kind.Bar": ("Кухня и напитки", "Oshxona va ichimliklar"),
    "MapObj.Kind.AdminDesk": ("Стойка админа", "Admin stoykasi"),
    "MapObj.Kind.Wardrobe": ("Вешалка", "Kiyim ilgich"),
    "MapObj.Kind.Toilet": ("WC", "WC"),
    "MapObj.Kind.Lounge": ("Зона отдыха", "Dam olish zonasi"),
    "MapObj.Kind.Stairs": ("Лестница", "Zinapoya"),
    "MapObj.Kind.Label": ("Надпись", "Yozuv"),
    "MapObj.HintLine": ("Зажмите мышку на клетке и ведите — получится прямая линия. Оставьте пустые клетки там, где проход.",
                        "Katakda sichqonchani bosib turib torting — to‘g‘ri chiziq chiqadi. O‘tish joyida bo‘sh katak qoldiring."),
    "MapObj.HintRect": ("Нажмите на клетку или зажмите мышку и выделите несколько клеток. Чтобы изменить или убрать — выберите «Места» и нажмите на объект.",
                        "Katakni bosing yoki sichqonchani bosib turib bir nechta katakni belgilang. O‘zgartirish yoki olib tashlash uchun «Joylar» ni tanlab, obyektni bosing."),
    "MapObj.Width": ("Ширина", "Eni"),
    "MapObj.Height": ("Высота", "Bo‘yi"),
    "MapObj.Remove": ("Убрать", "Olib tashlash"),
    "MapObj.MoveHint": ("Передвинуть — перетащите мышкой.", "Joyini o‘zgartirish — sichqoncha bilan suring."),
}
DYN = ["MapObj.Kind.Wall", "MapObj.Kind.Window", "MapObj.Kind.Entrance", "MapObj.Kind.Bar", "MapObj.Kind.AdminDesk",
       "MapObj.Kind.Wardrobe", "MapObj.Kind.Toilet", "MapObj.Kind.Lounge", "MapObj.Kind.Stairs"]
