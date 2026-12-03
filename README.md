# AI Playground

Небольшая песочница на Unity 6 (6000.3.10f1) с NPC-противниками. В проекте реализованы:

- **Behavior Tree**: своё лёгкое ядро (Sequence, реактивный Selector, Condition, Action, Wait, декораторы);
- **Utility AI**: considerations с кривыми отклика, компенсация по IAUS (Dave Mark), инерция выбора;
- **патрулирование, преследование, расследование шума и укрытие** на NavMesh (`com.unity.ai.navigation`);
- **восприятие**: конус зрения + line of sight, слух (выстрелы), память о последней позиции цели, оповещение союзников.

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

Цвет врага показывает текущее решение: зелёный — патруль, жёлтый — расследование, оранжевый — преследование, красный — атака, синий — укрытие.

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

## Структура

```
Assets/Scripts/AI/BehaviorTree   ядро BT + UtilitySelector
Assets/Scripts/AI/Utility        ResponseCurves, Consideration, UtilityAction, UtilityReasoner
Assets/Scripts/AI/Perception     Sensor (зрение, слух, память)
Assets/Scripts/AI/Navigation     MoveToNode, CoverPoint, CoverFinder, NavMeshBootstrap
Assets/Scripts/Enemy             EnemyAI: сборка дерева и utility-оценок
Assets/Scripts/Gameplay          игрок, оружие (hitscan), здоровье, камера, шум
Assets/Scripts/DebugTools        IMGUI-оверлей с решениями и оценками
Assets/Editor                    SandboxSceneBuilder: генерация сцены и запекание NavMesh
Assets/Tests                     EditMode (BT, Utility) и PlayMode (smoke по сцене) тесты
```

## Тесты

Window → General → Test Runner, или из командной строки:

```
Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode
```

PlayMode-тесты загружают сцену `Sandbox` и проверяют полный цикл: враги стоят на NavMesh и патрулируют, увидев игрока, атакуют, после ранения уходят в укрытие и лечатся, а на звук выстрела идут проверять.
