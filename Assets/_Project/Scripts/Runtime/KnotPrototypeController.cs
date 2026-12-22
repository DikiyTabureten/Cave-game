using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace CaveGame
{
    /// <summary>
    /// Связывает ввод, логику вязки (<see cref="KnotSession"/>) и представление.
    /// Всё визуальное создаётся кодом на старте; в сцене нужны только этот компонент и камера.
    /// </summary>
    public class KnotPrototypeController : MonoBehaviour
    {
        [Tooltip("Каталог узлов: откуда берётся выбранный узел и следующий за ним")]
        [SerializeField] private KnotCatalog catalog;
        [Tooltip("Неосвещаемый спрайтовый материал для линий и кружков")]
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Camera targetCamera;
        [Tooltip("Отступ вокруг узла при подгонке камеры, в юнитах")]
        [SerializeField] private float cameraPadding = 1.2f;
        [Tooltip("Доля высоты экрана сверху, которую занимает интерфейс")]
        [Range(0f, 0.5f)]
        [SerializeField] private float topUiFraction = 0.28f;
        [SerializeField] private KnotVisualSettings visuals = new KnotVisualSettings();
        [SerializeField] private ArtStyleSettings artStyle;

        [Header("Телефон")]
        [Tooltip("Auto — по платформе; Mobile — проверить мобильный режим в редакторе")]
        [SerializeField] private PlatformMode platformMode = PlatformMode.Auto;
        [Tooltip("Во сколько раз шире допуск отклонения и радиус захвата на тач-экране: палец толще курсора")]
        [Min(1f)]
        [SerializeField] private float mobileToleranceMultiplier = 1.5f;

        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        private KnotNavigator _navigator;
        private KnotDefinition _knot;
        private KnotSession _session;
        private FreeKnotSession _free;
        private FreeKnotView _freeView;
        private string _freeHint;
        private int _freeStep;
        private bool _freeComplete;
        private bool _usedGuide;
        private bool InCamp => KnotSelection.CampLesson.HasValue;
        private readonly Vector3[] _corners = new Vector3[4];
        private readonly Rect[] _panels = new Rect[4];
        private Rect _sheet;
        private Rect _frame;
        private Rect _lastSafeArea;
        private Vector2 _lastSize;
        private const string FreeGuideKey = "CaveGame.FreeFigureEight.ShowGuide";
        private const string FreeAutoKey = "CaveGame.FreeFigureEight.AutoLayer";
        private Vector2 _grabOffset;
        private KnotLayout _layout;
        private KnotRopeView _ropeView;
        private SlackView _slackView;
        // Пряди, повторяющие путь главной, и индексы их шагов.
        private readonly List<(int stepIndex, FollowStrandView view)> _followViews = new List<(int, FollowStrandView)>();
        private readonly List<(int stepIndex, WrapTrailView view)> _wrapViews = new List<(int, WrapTrailView)>();
        private StrandEndsView _strandEnds;
        private KnotGuideView _guideView;
        private KnotHud _hud;
        // Верёвка в стиле «тушь + заливка»: слои повторяют линии видов игры каждый кадр.
        private KnotInkRenderer _ink;
        private IPointerInput _input;
        private Vector2 _pointer;
        private bool _ignoreUntilRelease;
        // Переиспользуемые буферы отрисовки: начало каждого шага, которое заменил стык, и продолжение следа обмотки.
        private float[] _joinFrom = new float[0];
        private readonly List<Vector2> _continuation = new List<Vector2>();

        public KnotSession Session => _session;
        public KnotLayout Layout => _layout;

        private void Awake()
        {
            if (catalog == null || catalog.AvailableKnots.Count == 0 || lineMaterial == null)
            {
                Debug.LogError("KnotPrototypeController: не назначены каталог узлов или материал. " +
                               "Пересоберите сцены через Tools/Cave Game/Build All Scenes.", this);
                enabled = false;
                return;
            }

            // Узел выбирают в меню. Если сцену открыли напрямую, начинаем с первого узла каталога.
            if (KnotSelection.Navigator == null) KnotSelection.Select(catalog.AvailableKnots, 0);
            _navigator = KnotSelection.Navigator;
            _knot = _navigator.Current;

            if (targetCamera == null) targetCamera = Camera.main;
            targetCamera.backgroundColor = visuals.backgroundColor;
            targetCamera.clearFlags = CameraClearFlags.SolidColor;

            bool mobile = PlatformProfile.IsMobile(platformMode);

            _input = new InputSystemPointerInput();
            _layout = new KnotLayout(_knot);
            if (_knot.HasAnchors) new KnotAnchorView(transform, _knot.anchors, lineMaterial, visuals);
            if (catalog.IsFree(KnotSelection.Mode, _knot))
            {
                _free = new FreeKnotSession(_knot, mobile ? mobileToleranceMultiplier : 1f, _layout, checkAtEnd: true);
                _free.SetAutomatic(!InCamp && PlayerPrefs.GetInt(FreeAutoKey, 0) != 0);
                _freeView = new FreeKnotView(transform, UiFactory.CreateCanvas(transform, "FreeUI"), _free,
                    visuals, lineMaterial, artStyle, mobile ? visuals.mobileGripScale : 1f, _layout);
                _freeView.ShowGuide = !InCamp && PlayerPrefs.GetInt(FreeGuideKey, 0) != 0;
                if (KnotSelection.WithEcho)
                {
                    _freeView.StartEcho((TraceStep)_knot.steps[0], ArtStyleSettings.Button(artStyle));
                    _usedGuide = true;
                }
                _freeView.SettingsChanged += SaveFreeSettings;
                _freeView.RetryRequested += Restart;
                CreateHudAndInk();
                _hud.ShowStep(_free.Step, _knot.steps.Count, _free.Message);
                Canvas.ForceUpdateCanvases();
                _hud.Tick(0);
                return;
            }

            _session = new KnotSession(_knot, mobile ? mobileToleranceMultiplier : 1f);
            _session.StepCompleted += _ => RefreshStepText();
            _session.Completed += OnCompleted;

            _ropeView = new KnotRopeView(transform, _knot, _layout, lineMaterial, visuals);
            _slackView = new SlackView(transform, _knot, lineMaterial, visuals);
            for (int i = 0; i < _knot.steps.Count; i++)
            {
                if (_knot.steps[i] is FollowStep)
                {
                    _followViews.Add((i, new FollowStrandView(transform, _knot, i, _layout, _ropeView, lineMaterial, visuals)));
                }
                else if (_knot.steps[i] is WrapStep)
                {
                    _wrapViews.Add((i, new WrapTrailView(transform, _knot, i, lineMaterial, visuals)));
                }
            }

            // На телефоне маркер конца крупнее: палец закрывает маленький кружок, а конец верёвки должно быть видно.
            float markerScale = mobile ? visuals.mobileGripScale : 1f;
            var guideStyle = artStyle != null ? artStyle.guide : null;
            _guideView = new KnotGuideView(transform, lineMaterial, visuals, guideStyle, markerScale);
            _strandEnds = new StrandEndsView(transform, _knot, lineMaterial, visuals, guideStyle, markerScale);
            CreateHudAndInk();
            _pointer = _session.EndPosition;
            RefreshStepText();
        }

        private void SaveFreeSettings()
        {
            if (InCamp)
            {
                _usedGuide |= _freeView.ShowGuide || _free.Automatic;
                return;
            }
            PlayerPrefs.SetInt(FreeGuideKey, _freeView.ShowGuide ? 1 : 0);
            PlayerPrefs.SetInt(FreeAutoKey, _free.Automatic ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void CreateHudAndInk()
        {
            _hud = new KnotHud(transform, _knot, visuals, _navigator.HasNext, artStyle, InCamp);
            _hud.RestartRequested += Restart;
            _hud.NextRequested += OpenNextKnot;
            _hud.MenuRequested += OpenMenu;

            if (artStyle != null && artStyle.inkRopeInGame)
            {
                _ink = new KnotInkRenderer(transform, artStyle.knotInk, lineMaterial, artStyle.inkHatchMaterial,
                    artStyle.ropeLayMaterial, InkWorldPerPixel(), Resources.Load<Shader>("VectorRope"));
            }

        }

        /// <summary>Пиксель кадра высотой 1080 в мировых единицах: контур опор задан в пикселях макета.</summary>
        private float InkWorldPerPixel() => targetCamera.orthographicSize * 2f / 1080f;

        private void OnEnable()
        {
            // Пока вяжут, экран не гаснет: палец может надолго замереть, читая подсказку.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void OnDestroy() => _ink?.Dispose();

        private void OnDisable()
        {
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        private void Update()
        {
            // Системная «Назад» на Android приходит как Escape.
            if (BackButton.WasPressed())
            {
                OpenMenu();
                return;
            }

            FitCamera();
            if (_freeView != null && _freeView.EchoBusy) _freeView.TickEcho(Time.unscaledDeltaTime);
            else HandleInput();
            Render();
            _hud.Tick(Time.unscaledDeltaTime);
            _freeView?.LayoutReview(targetCamera, _sheet, _panels);

            if (_ink != null)
            {
                _ink.WorldPerPixel = InkWorldPerPixel();
                _ink.Sync();
            }
        }

        public void Restart()
        {
            if (_free != null)
            {
                if (KnotSelection.WithEcho)
                {
                    _freeView.SkipEcho();
                    if (_freeComplete) _freeView.ShowGuide = false;
                }
                else _free.Reset();
                _usedGuide = _freeView.ShowGuide || _free.Automatic;
                _freeComplete = false;
                _hud.ShowCompletion(false);
                _ignoreUntilRelease = true;
                return;
            }
            _session.Reset();
            _ignoreUntilRelease = true;
            _hud.ShowCompletion(false);
            RefreshStepText();
        }

        public void OpenNextKnot()
        {
            if (!_navigator.MoveNext()) return;
            // Сцена пересобирается заново уже со следующим узлом из KnotSelection.
            SceneManager.LoadScene(SceneNames.KnotPrototype);
        }

        public void OpenMenu()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }

        private void HandleInput()
        {
            var sample = _input.Poll();
            if (sample.Phase == PointerPhase.None) return;

            _pointer = ScreenToKnot(sample.ScreenPosition);
            if (_free != null)
            {
                HandleFreeInput(sample);
                return;
            }

            switch (sample.Phase)
            {
                case PointerPhase.Pressed:
                    // Нажатие по кнопке интерфейса не должно хватать верёвку.
                    _ignoreUntilRelease = IsOverUi(sample.ScreenPosition);
                    if (!_ignoreUntilRelease) _session.PointerDown(_pointer);
                    break;
                case PointerPhase.Moved:
                    if (!_ignoreUntilRelease) _session.PointerMove(_pointer);
                    break;
                case PointerPhase.Released:
                    _ignoreUntilRelease = false;
                    _session.PointerUp();
                    break;
            }
        }

        private void HandleFreeInput(PointerSample sample)
        {
            switch (sample.Phase)
            {
                case PointerPhase.Pressed:
                    _ignoreUntilRelease = IsOverUi(sample.ScreenPosition);
                    if (!_ignoreUntilRelease && _free.Reviewing)
                    {
                        _free.FocusAt(_pointer);
                        break;
                    }
                    if (!_ignoreUntilRelease && _free.Grab(_pointer)) _grabOffset = _free.End - _pointer;
                    break;
                case PointerPhase.Moved:
                    if (_ignoreUntilRelease || !_free.Holding) break;
                    Vector2 start = targetCamera.WorldToScreenPoint(transform.TransformPoint(_free.End));
                    Vector2 desired = targetCamera.WorldToScreenPoint(transform.TransformPoint(_pointer + _grabOffset));
                    float margin = Mathf.Min(_sheet.width, _sheet.height) * 0.018f;
                    Vector2 end = Vector2.Max(_sheet.min + Vector2.one * margin,
                        Vector2.Min(_sheet.max - Vector2.one * margin, desired));
                    foreach (var panel in _panels) end = FreeSheet.Avoid(start, end, panel, margin);
                    _free.Move(ScreenToKnot(end) - _grabOffset);
                    break;
                case PointerPhase.Released:
                    _ignoreUntilRelease = false;
                    _free.Release();
                    break;
            }
        }

        private void Render()
        {
            if (_free != null)
            {
                _freeView.Render(GuideLayout.PixelsPerUnit(targetCamera.orthographicSize), Time.unscaledDeltaTime);
                string hint = KnotSelection.WithEcho ? _freeView.EchoHint() : _free.Message;
                if (_freeHint != hint || _freeStep != _free.Step)
                {
                    _freeHint = hint;
                    _freeStep = _free.Step;
                    _hud.ShowStep(_free.Step, _knot.steps.Count, _freeHint);
                }
                if (_freeComplete != _freeView.Tightened)
                {
                    _freeComplete = _freeView.Tightened;
                    if (_freeComplete)
                    {
                        if (InCamp) RecordCampResult();
                        else _hud.ShowFreeResult(_free);
                    }
                    _hud.ShowCompletion(_freeComplete);
                }
                return;
            }
            bool completed = _session.State == KnotSessionState.Completed;
            int current = _session.CurrentStepIndex;
            if (_joinFrom.Length != _session.StepCount) _joinFrom = new float[_session.StepCount];
            for (int i = 0; i < _joinFrom.Length; i++) _joinFrom[i] = _session.StepJoinFrom(i);
            _ropeView.Render(new KnotProgress(current, _session.LaidStepDistance, completed, _joinFrom));
            _slackView.Render(_session);

            foreach (var (stepIndex, view) in _followViews)
            {
                float laid = completed || current > stepIndex ? float.MaxValue
                    : current == stepIndex ? _session.StepDistance
                    : 0f;
                view.Render(laid);
            }

            foreach (var (stepIndex, view) in _wrapViews)
            {
                if (!completed && current < stepIndex)
                {
                    view.Hide();
                    continue;
                }

                // Обмотка пройдена: след продолжается к следующему шагу той же пряди, когда до него дошли,
                // чтобы верёвка не рвалась.
                _continuation.Clear();
                int nextIndex = NextStepOfStrand(stepIndex);
                bool reached = nextIndex >= 0 && (completed || current >= nextIndex);
                // Следующая обмотка сама начинается с конца этого следа — продолжать его не нужно.
                var nextChecker = nextIndex >= 0 ? _session.Checker(nextIndex) : null;
                if (reached && nextChecker is IJoinedPathChecker joined && joined.JoinLength > 0f)
                {
                    // Ход по точкам начат стыком от конца следа: след тянется по уложенной части стыка.
                    float laid = completed || current > nextIndex ? joined.JoinLength
                        : Mathf.Min(_session.StepDistance, joined.JoinLength);
                    _continuation.Add(joined.Path.PointAt(laid));
                }
                else if (reached && !(nextChecker is ITrailStepChecker) && nextChecker is IPathStepChecker next && next.Path != null)
                {
                    _continuation.Add(next.Path.Start);
                }
                view.Render((WrapChecker)_session.Checker(stepIndex), _continuation);
            }

            if (completed)
            {
                _guideView.Hide();
                _strandEnds.Hide();
                return;
            }

            float pixelsPerUnit = GuideLayout.PixelsPerUnit(targetCamera.orthographicSize);
            _strandEnds.Render(_session, pixelsPerUnit);
            var path = _session.CurrentPath;
            if (path != null)
            {
                _guideView.Render(path, _session.StepDistance, _session.EndPosition,
                    _pointer, _session.IsHolding, _session.IsDeviating,
                    visuals.SegmentColor(_session.CurrentStepIndex), pixelsPerUnit);
            }
            else
            {
                _guideView.Hide();
            }

            if (_session.WrongStrandId != null) _hud.ShowWrongStrand();
            else _hud.ShowDeviation(_session.IsHolding && _session.IsDeviating);
        }

        /// <summary>Следующий шаг той же пряди; −1 — таких больше нет.</summary>
        private int NextStepOfStrand(int stepIndex)
        {
            string strand = _knot.steps[stepIndex].strandId;
            for (int i = stepIndex + 1; i < _knot.steps.Count; i++)
            {
                if (_knot.steps[i].strandId == strand) return i;
            }
            return -1;
        }

        private void OnCompleted()
        {
            RecordCampResult();
            _hud.ShowCompletion(true);
        }

        private void RecordCampResult()
        {
            if (!(KnotSelection.CampLesson is int lesson)) return;
            var progress = CampSave.Load(KnotSelection.Chapter);
            if (EchoIntro.FirstStar(progress, lesson, KnotSelection.Mode))
                KnotSelection.ShowFirstStar = true;
            bool manual = _free != null && _free.ManualCount == _free.Crossings.Count;
            progress.Complete(lesson, KnotSelection.Mode, manual, _usedGuide);
            CampSave.Write(progress);
            string note = progress.Stars(lesson) == 3 ? "Все три звезды получены!"
                : _free == null ? "Урок пройден. Продолжай путь по карте."
                : !manual ? "Для второй звезды выбери все слои вручную."
                : _usedGuide ? "Для третьей звезды попробуй без подсказок."
                : $"Осталось решить задачу в испытании «{progress.Chapter.Challenge}».";
            if (KnotSelection.WithEcho && manual && _usedGuide && progress.Stars(lesson) == 2)
                note = "Эхо — Две звезды! Попробуй без подсказок и ответь в финале главы.";
            _hud.ShowCampResult(progress.Stars(lesson), note);
        }

        private void RefreshStepText()
        {
            int index = Mathf.Min(_session.CurrentStepIndex, _knot.steps.Count - 1);
            _hud.ShowStep(index, _knot.steps.Count, _knot.steps[index].hint);
        }

        private Vector2 ScreenToKnot(Vector2 screen)
        {
            float depth = transform.position.z - targetCamera.transform.position.z;
            Vector3 world = targetCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            return transform.InverseTransformPoint(world);
        }

        /// <summary>
        /// Вписывает весь узел в кадр под интерфейсом с учётом соотношения сторон экрана.
        /// </summary>
        private void FitCamera()
        {
            var rope = _layout.Rope;
            Vector2 min = rope[0];
            Vector2 max = rope[0];
            // Все пряди в кадре: коренные части и ходы по точкам каждой.
            foreach (var chain in _layout.Chains)
            {
                for (int i = 0; i < chain.Rope.Count; i++)
                {
                    min = Vector2.Min(min, chain.Rope[i]);
                    max = Vector2.Max(max, chain.Rope[i]);
                }
            }

            for (int s = 1; s < _knot.strands.Count; s++)
            {
                foreach (var point in _knot.strands[s].startPath)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }

            // Опоры тоже должны целиком попадать в кадр.
            foreach (var anchor in _knot.anchors)
            {
                anchor.shape.GetBounds(out Vector2 anchorMin, out Vector2 anchorMax);
                min = Vector2.Min(min, anchorMin);
                max = Vector2.Max(max, anchorMax);
            }

            Vector2 size = max - min + Vector2.one * (cameraPadding * 2f);
            float aspect = Mathf.Max(0.1f, targetCamera.aspect);
            if (_free != null)
            {
                FitFreeSheet(size, transform.TransformPoint((min + max) * 0.5f));
                return;
            }
            float visibleHeightFraction = 1f - topUiFraction;
            float halfHeight = Mathf.Max(size.y / visibleHeightFraction, size.x / aspect) * 0.5f;
            targetCamera.orthographicSize = halfHeight;

            // Сдвигаем камеру вверх, чтобы узел оказался в свободной нижней части экрана.
            Vector2 center = transform.TransformPoint((min + max) * 0.5f);
            float shift = halfHeight * topUiFraction;
            var cameraTransform = targetCamera.transform;
            cameraTransform.position = new Vector3(center.x, center.y + shift, cameraTransform.position.z);
        }

        private Rect PanelBounds(RectTransform panel)
        {
            panel.GetWorldCorners(_corners);
            Vector2 min = _corners[0], max = min;
            foreach (var p in _corners)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void FitFreeSheet(Vector2 size, Vector2 center)
        {
            Rect screen = targetCamera.pixelRect;
            if (screen.height < 1 || screen.width < 1) return;
            _freeView.LayoutControls();
            _panels[0] = PanelBounds(_hud.HintCard);
            _panels[1] = PanelBounds(_hud.MenuCard);
            _panels[2] = PanelBounds(_freeView.Actions);
            _panels[3] = PanelBounds(_freeView.Options);
            // Масштаб фиксируем между изменениями экрана, иначе при смене текста прыгает верёвка.
            if (_lastSize != screen.size || _lastSafeArea != Screen.safeArea)
            {
                _lastSize = screen.size;
                _lastSafeArea = Screen.safeArea;
                _sheet = FreeSheet.Bounds(screen, _lastSafeArea);
                _frame = _sheet;
                _frame.yMin = Mathf.Min(_sheet.center.y - _sheet.height * 0.16f,
                    Mathf.Max(_sheet.yMin, Mathf.Max(_panels[2].yMax, _panels[3].yMax)));
                _frame.yMax = Mathf.Max(_sheet.center.y + _sheet.height * 0.16f,
                    Mathf.Min(_sheet.yMax, Mathf.Min(_panels[0].yMin, _panels[1].yMin)));
            }
            float unit = Mathf.Max(size.x / _frame.width, size.y / _frame.height);
            targetCamera.orthographicSize = unit * screen.height * 0.5f;
            Vector2 position = center + (screen.center - _frame.center) * unit;
            var cam = targetCamera.transform;
            cam.position = new Vector3(position.x, position.y, cam.position.z);
        }

        /// <summary>
        /// Есть ли под точкой экрана кнопка или панель. Проверяем лучом по UI в этой точке:
        /// IsPointerOverGameObject() смотрит только на мышь и не видит касаний.
        /// </summary>
        private bool IsOverUi(Vector2 screenPosition)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            var data = new PointerEventData(eventSystem) { position = screenPosition };
            _uiHits.Clear();
            eventSystem.RaycastAll(data, _uiHits);
            return _uiHits.Count > 0;
        }
    }
}
