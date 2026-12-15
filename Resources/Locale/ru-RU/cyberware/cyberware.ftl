# Cyberware

alerts-cyberware-load-name = Нейронагрузка
alerts-cyberware-load-desc = Суммарная нейронагрузка установленных киберимплантов. Нажмите, чтобы открыть диагностику.

cyberware-status-title = Диагностика киберимплантов
cyberware-status-load = НЕЙРОНАГРУЗКА
cyberware-status-hint = Нажмите на иконку тела в панели статуса, чтобы открыть это окно.

cyberware-card-empty = НЕ УСТАНОВЛЕНО
cyberware-card-details = { $quality } · { $load }% · { $tier }

cyberware-zone-eyes = ЛОБНАЯ ДОЛЯ / ГЛАЗА
cyberware-zone-operating-system = ОПЕРАЦИОННАЯ СИСТЕМА
cyberware-zone-circulatory = КРОВЕНОСНАЯ / ИММУННАЯ
cyberware-zone-nervous-system = НЕРВНАЯ СИСТЕМА
cyberware-zone-skeleton-skin = СКЕЛЕТ / КОЖА
cyberware-zone-arms = РУКИ / ЛАДОНИ
cyberware-zone-legs = НОГИ

cyberware-quality-poor = Плохое
cyberware-quality-standard = Обычное
cyberware-quality-high = Высокое

cyberware-tier-civilian = ГРАЖД
cyberware-tier-military = ВОЕН

cyberware-console-title = Терминал Риппердока
cyberware-console-load = НЕЙРОНАГРУЗКА
cyberware-console-patient = ПАЦИЕНТ: { $name }
cyberware-console-no-patient-ui = НА СТОЛЕ НЕТ ПАЦИЕНТА
cyberware-console-patient-slots = СЛОТЫ ПАЦИЕНТА
cyberware-console-source-slot = Слот аппарата
cyberware-console-source-hand = Рука
cyberware-console-install = Установить
cyberware-console-extract = Извлечь
cyberware-console-eject-slot = Извлечь чип из слота
cyberware-console-implant = { $name } · { $quality } · { $load }%
cyberware-console-implant-none = Имплант не выбран
cyberware-console-forecast = Прогноз: { $current } → { $forecast } / { $max }%
cyberware-console-skillcheck = Хирургический скиллчек активен: удерживайте стрелку в зелёной дуге клавишей SPACE. Escape отменяет процедуру.
cyberware-console-emagged = Блокировка доступа снята.

cyberware-console-no-patient = На столе нет пациента.
cyberware-console-no-implant = Имплант не выбран.
cyberware-console-no-implant-zone = В этой зоне нет импланта.
cyberware-console-wrong-implant = Этот аппарат не работает с таким имплантом.
cyberware-console-installed = Имплант установлен.
cyberware-console-extracted = Имплант извлечён.
cyberware-console-slot-empty = Слот аппарата пуст.
cyberware-console-access-denied = Доступ запрещён.

cyberware-reason-no-container = Пациент не может принимать киберимпланты.
cyberware-reason-no-implant = Это не киберимплант.
cyberware-reason-zone-occupied = В этой зоне уже стоит имплант.

cyberware-slot-implant = киберимплант

ent-CyberImplantPlaceholderCiv = гражданский киберимплант
ent-CyberImplantPlaceholderMil = военный киберимплант
ent-CyberImplantBikeHorn = имплант «Акустический клаксон»
    .desc = Гражданский звуковой излучатель в руку. Гудком велосипедного клаксона сбивает с ног всё живое в радиусе 3 тайлов, включая самого носителя, если качество установки ниже высокого.

ent-ActionCyberwareHorn = Акустический клаксон
    .desc = Издать оглушительный гудок, сбивающий с ног всех в радиусе 3 тайлов.

ent-CyberwareAutodoc = гражданский автодок
ent-CyberwareRipperdoc = военный риппердок


ent-CyberImplantSandevistanRnd = Сандевистан Mk.I (R&D)
    .desc = Военный чип в операционную систему от НИОКР станции. На 4.5 секунды разгоняет рефлексы носителя, замедляет окружение в радиусе 10 тайлов и тормозит пули. Интеграция врастает в позвоночник: извлечь чип можно только у мёртвого пациента.
ent-CyberImplantSandevistanSyndicate = Сандевистан «Фалькон» (Синдикат)
    .desc = Военный чип в операционную систему работы Синдиката. На 5.5 секунды разгоняет рефлексы носителя, замедляет окружение в радиусе 10 тайлов и тормозит пули. Каждый запуск выжигает нервную систему: после остановки владелец получает 8 ед. яда и клеточного урона, если в крови нет нейропозина. Извлекается только посмертно.
ent-CyberImplantSandevistanCentcom = Сандевистан «Варп-Дансер» (Центком)
    .desc = Военный чип в операционную систему, собранный для Центком. На 6.5 секунды разгоняет рефлексы носителя, почти останавливает окружение в радиусе 10 тайлов и подвешивает пули в воздухе. Интеграция врастает в позвоночник: извлечь чип можно только у мёртвого пациента.
ent-NeuropozyneMedipen = автоинъектор «Нейропозин»
    .desc = Одноразовый автоинъектор с 10 ед. нейропозина. Снимает токсины и купирует отторжение имплантов на пять минут. Вторая доза подряд — передозировка.
reagent-name-neuropozyne = нейропозин
reagent-desc-neuropozyne = Иммунодепрессант для кибернетизированных организмов. Подавляет отторжение имплантов и выводит токсины, но в дозе свыше 15 ед. превращается в яд.
ent-ActionCyberwareSandevistan = Сандевистан
    .desc = Разогнать рефлексы и замедлить всё вокруг на несколько секунд.
cyberware-sandevistan-extract-alive = КРИТИЧЕСКАЯ ИНТЕГРАЦИЯ В ПОЗВОНОЧНИК: ИЗВЛЕЧЕНИЕ ВОЗМОЖНО ТОЛЬКО ПОСМЕРТНО

ent-CyberImplantReflexDodger = Рефлекторный уклонитель
    .desc = Военный имплант в нервную систему. Делает короткий рывок в сторону курсора и оставляет синие силуэты.
ent-CyberImplantMantisBlades = «Клинки Богомола»
    .desc = Военный имплант в руки с двумя высокочастотными лезвиями, спрятанными в предплечьях. Лезвия режут плоть и броню и достаточно быстры, чтобы парировать целый мир.
ent-MantisBladeWeapon = клинок богомола
    .desc = Высокочастотное лезвие, выдвинутое из кибернетического предплечья.
ent-ActionToggleMantisBlades = Клинки Богомола
    .desc = Выдвинуть или убрать лезвия, спрятанные в предплечьях.

cyberware-mantis-blades-no-hands = Для выдвижения лезвий нужны руки.
cyberware-mantis-blades-failed = Нет свободной руки для лезвия.
cyberware-mantis-blades-poor-cut = Плохо закреплённое лезвие режет собственную руку!

ent-CyberImplantSubdermalArmor = Подкожная броня
    .desc = Гражданская сетка композитных пластин под кожей. Немного замедляет носителя, смягчает ушибы, режущий, колющий урон и ожоги, а также останавливает кровотечение, не восстанавливая здоровье.
ent-CyberImplantReinforcedTendons = Усиленные сухожилия ног
    .desc = Гражданский имплант в ноги. Сокращает оглушение и сбивание с ног и позволяет совершить прыжок по кнопке действия.
ent-ActionCyberLeap = Кибер-прыжок
    .desc = Прыгнуть вперёд на усиленных сухожилиях ног.

ent-SyndicateMiniRipperdoc = мини-риппердок Синдиката
    .desc = Переносной одноразовый риппердок синдикатской сборки. Доступ ему не нужен, но работает он только после закрепления гаечным ключом на полу и перегорает в хлам после одной операции.

cyberware-disposable-ripperdoc-anchor-required = Сначала закрепите аппарат на полу гаечным ключом.
cyberware-disposable-ripperdoc-burned-out = ОДНОРАЗОВЫЙ РИППЕРДОК СИНДИКАТА ПЕРЕГОРЕЛ И РАССЫПАЛСЯ В ХЛАМ!

cyberware-reflex-dodge-evaded = Атака промахнулась во время i-фрейма рефлексного уклонения.

cyberware-biopump-slots = Капсулы бионасоса
cyberware-biopump-slot = Капсула { $index }
cyberware-biopump-slot-empty = пусто
cyberware-biopump-slot-filled = { $volume }u
cyberware-biopump-slot-insert = Вставить
cyberware-biopump-slot-extract = Извлечь
cyberware-biopump-no-item = В руке нет препарата.
