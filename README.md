# AI Playground

Небольшая песочница на Unity 6 (6000.3.10f1) с NPC-противниками. В проекте реализованы:

- **Behavior Tree**: своё лёгкое ядро (Sequence, реактивный Selector, Condition, Action, Wait, декораторы);
- **Utility AI**: considerations с кривыми отклика, компенсация по IAUS (Dave Mark), инерция выбора;
- **патрулирование, преследование, расследование шума и укрытие** на NavMesh (`com.unity.ai.navigation`);
- **восприятие**: конус зрения + line of sight, слух (выстрелы), память о последней позиции цели, оповещение союзников;
- **анимированные враги**: скелеты-арбалетчики из [KayKit Skeletons](https://kaylousberg.itch.io/kaykit-skeletons) (CC0) с ходьбой, бегом, прицеливанием, выстрелом, перезарядкой, реакцией на попадание, смертью и подъёмом с земли при респавне;
- **анимированный игрок**: Rogue из [KayKit Adventurers](https://kaylousberg.itch.io/kaykit-adventurers) (CC0) с двуручным арбалетом. Ноги бегут/стрейфят/пятятся по направлению движения, а корпус отдельным слоем целится и стреляет туда, куда смотрит мышь.

## Запуск

1. Откройте папку проекта в Unity 6000.3.10f1 (или новее).
2. Откройте сцену `Assets/Scenes/Sandbox.unity` и нажмите Play.

Сцену можно пересобрать с нуля через меню **AIPlayground → Build Sandbox Scene**. Скрипт создаёт арену, укрытия, точки укрытия, маршруты патруля, игрока и врагов, а затем запекает NavMesh.

### Управление

| Клавиша | Действие |
|---|---|
| WASD | движение |
| Мышь | прицеливание |
| ЛКМ | стрельба |
| R | перезарядка |
| F1 | показать/скрыть оценки Utility AI над врагами |

Цвет кольца под врагом показывает текущее решение: зелёный — патруль, жёлтый — расследование, оранжевый — преследование, красный — атака, синий — укрытие.

## Как устроен ИИ

```
Root (Selector)
├── Dead (Sequence): IsDead → WaitForRespawn
└── Brain (UtilitySelector)            ← Utility AI выбирает ветку каждый тик
    ├── Patrol:      MoveTo(waypoint) → NextWaypoint → Wait
    ├── Investigate: MoveTo(lastKnown) → LookAround → Forget
    ├── Chase:       MoveTo(target)    (перестраивает путь за движущейся целью)
    ├── Attack:      Stop → Face → Shoot, пока цель видна
    └── Take cover:  PickCover → MoveTo(cover) → Hold (перезарядка / лечение)
```

Utility AI отвечает за то, **что** делать, а ветки Behavior Tree — за то, **как** это делать. При смене решения `UtilitySelector` прерывает (`Abort`) текущую ветку, поэтому узлы корректно освобождают ресурсы: укрытие, остановку агента и т.д.

| Действие | Вес | Considerations |
|---|---|---|
| Patrol | 0.35 | спокойствие (1 − awareness) |
| Investigate | 0.7 | есть зацепка, цель не видна, awareness |
| Chase | 0.8 | цель видна, дистанция больше дальности атаки (logistic), здоровье |
| Attack | 0.9 | цель видна, в радиусе (inverse logistic), есть патроны, здоровье не низкое |
| Take cover | 1.0 | есть угроза, уязвимость (низкое HP / перезарядка), доступно укрытие |

**Поиск укрытия** (`CoverFinder`) перебирает точки `CoverPoint`, сгенерированные вокруг препятствий. Каждую точку он прижимает к NavMesh, проверяет рейкастом, что она закрыта от угрозы, и оценивает по длине пути NavMesh, близости к врагу и направлению бега (бег навстречу угрозе штрафуется). Точку можно занять (`TryClaim`), поэтому два бота не прячутся за одной и той же.

## Модели и анимации

Модели скелетов (Rogue и Warrior) и арбалет взяты из пака KayKit Character Pack: Skeletons 1.0 (автор Kay Lousberg, лицензия CC0, см. `Assets/ThirdParty/KayKit_Skeletons/LICENSE.txt`). В FBX уже есть 95 клипов, из них используются:

| Состояние Animator | Клип | Когда |
|---|---|---|
| Locomotion (1D blend по `Speed`) | Idle / Walking_A / Running_A | скорость NavMeshAgent |
| Aim | 2H_Ranged_Aiming | решение Attack |
| Shoot | 2H_Ranged_Shoot | событие `Weapon.Fired` |
| Reload | 2H_Ranged_Reload | событие `Weapon.ReloadStarted` |
| Hit | Hit_A | событие `Health.Damaged` |
| Death | Death_A | событие `Health.Died` |
| Rise | Skeletons_Awaken_Floor | респавн: скелет собирается с земли |

ИИ ничего не знает про анимацию. `EnemyAnimator` подписывается на события оружия и здоровья, читает скорость агента и решение мозга и делает cross-fade между состояниями. Animator Controller (`Assets/Animations/Skeleton.controller`) генерирует `EnemyModelSetup` при сборке сцены. Там же арбалет крепится к кости `handslot.r`: его поворот вычисляется в позе прицеливания так, чтобы дуло смотрело вперёд.

### Игрок

Игрок — Rogue из KayKit Character Pack: Adventurers 1.0 (Kay Lousberg, CC0, `Assets/ThirdParty/KayKit_Adventurers`). Управление twin-stick: игрок бежит в одну сторону, а смотрит и стреляет в другую, поэтому `Assets/Animations/Player.controller` состоит из двух слоёв:

| Слой | Состояния | Чем управляется |
|---|---|---|
| Base | Locomotion (2D Freeform Directional по `MoveX`/`MoveZ`: Idle, Running_A, Walking_Backwards, Running_Strafe_Left/Right), Death | скорость CharacterController в локальных осях игрока |
| UpperBody (AvatarMask от `spine` вверх) | Empty, Aim, Shoot, Reload, Hit | `PlayerAnimator`: вес слоя плавно растёт, пока зажата ЛКМ, идёт перезарядка или игрок получил урон |

Контроллер и маску генерирует `PlayerModelSetup`. Общий код импорта KayKit-моделей и крепления оружия лежит в `KayKitModelUtility`.

## Звуки

Звуки выстрелов, попаданий, перезарядки, шагов, урона и смерти синтезированы скриптом `Tools/generate_sounds.py` (Python + numpy) и лежат в `Assets/Audio`. Это собственная генерация, поэтому сторонней лицензии у них нет. Чтобы поменять звучание, правьте параметры в скрипте и запустите `python Tools/generate_sounds.py`.

| Звук | Как сделан | Кто проигрывает |
|---|---|---|
| `Crossbow_Shot_1..3` | щелчок спуска, звон тетивы (Karplus–Strong), свист болта, глухой удар приклада | `WeaponAudio` на событии `Weapon.Fired`, случайный клип и высота тона |
| `Hit_Body_1..3` | глухой удар и хруст кости (враги — скелеты) | `WeaponAudio` в точке попадания, если болт попал в персонажа (`Weapon.Hit` с целью) |
| `Hit_Surface_1..3` | резкий щелчок, стук по дереву/камню, дрожание древка | там же, если болт попал в стену, укрытие или пол |
| `Reload_Start` | трещотка взвода с нарастающим тоном и скрип тетивы | `WeaponAudio` на `Weapon.ReloadStarted` |
| `Reload_End` | защёлка и короткий звон тетивы | `WeaponAudio` на `Weapon.Reloaded`, когда магазин снова полон |
| `Player_Hurt_1..3`, `Player_Death` | голос: импульсы голосовых связок через формантные фильтры («ух!», затухающий стон), в конце смерти удар тела о землю | `HealthAudio` на `Health.Damaged` / `Health.Died` |
| `Skeleton_Hurt_1..3`, `Skeleton_Death` | дребезг костей и стук грудной клетки; при смерти скелет рассыпается и череп докатывается до остановки | `HealthAudio` у врагов |
| `Footstep_1..5` | удар пятки (затухающий синус) и шорох подошвы (фильтрованный шум) | `Footsteps`: шаг через каждые 1.1–1.75 м пройденного пути, длина шага растёт со скоростью; у скелетов тон выше и громкость ниже |

Шаги считаются по пройденному расстоянию, а не по событиям анимации, поэтому одинаково работают для CharacterController игрока и NavMeshAgent врагов. `AudioListener` вынесен из камеры, которая висит в 20 м над ареной: `TopDownCamera` держит его на уровне головы игрока и поворачивает по камере. Громкость тогда зависит от расстояния до игрока, а лево и право совпадают с экраном.

## Структура

```
Assets/Scripts/AI/BehaviorTree   ядро BT + UtilitySelector
Assets/Scripts/AI/Utility        ResponseCurves, Consideration, UtilityAction, UtilityReasoner
Assets/Scripts/AI/Perception     Sensor (зрение, слух, память)
Assets/Scripts/AI/Navigation     MoveToNode, CoverPoint, CoverFinder, NavMeshBootstrap
Assets/Scripts/Enemy             EnemyAI (дерево + utility-оценки), EnemyAnimator
Assets/Scripts/Gameplay          игрок и PlayerAnimator, оружие (hitscan), здоровье, камера, шум, WeaponAudio, Footsteps, HealthAudio
Assets/Scripts/DebugTools        IMGUI-оверлей с решениями и оценками
Assets/Editor                    SandboxSceneBuilder (сцена, NavMesh), Enemy/PlayerModelSetup (модели, Animator), KayKitModelUtility, SoundSetup
Assets/Audio                     синтезированные звуки выстрелов, попаданий, перезарядки, шагов, урона и смерти
Assets/ThirdParty                модели KayKit Skeletons и Adventurers (CC0)
Assets/Tests                     EditMode (BT, Utility) и PlayMode (smoke по сцене) тесты
Tools/generate_sounds.py         генератор звуков
```

## Тесты

Window → General → Test Runner, или из командной строки:

```
Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode
```

PlayMode-тесты загружают сцену `Sandbox` и проверяют полный цикл: враги стоят на NavMesh и патрулируют, увидев игрока, атакуют, после ранения уходят в укрытие и лечатся, на звук выстрела идут проверять, а анимации переключаются вслед за ИИ: ходьба → смерть → подъём → патруль. У игрока при стрейфе со стрельбой ноги получают `MoveX`, а верхний слой включается. Звуковой тест проверяет, что стоящий игрок не шагает, за секунду бега делает 2–5 шагов, выстрел проигрывает клип, а патрулирующие враги тоже шагают. Ещё один тест проверяет, что попадание во врага звучит как удар по телу, в пол — как удар по поверхности, а перезарядка играет начало и конец. Тест `HealthAudio` проверяет, что два быстрых попадания дают один вскрик (пауза 0.35 с), а смертельный удар играет только звук смерти, один раз.
