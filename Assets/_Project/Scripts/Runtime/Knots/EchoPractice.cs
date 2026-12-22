namespace CaveGame
{
    // Упражнение использует ту же историю ходов, что и обычная попытка.
    public sealed class EchoPractice
    {
        public enum Action { Demo, Over, Undo, Under, Continue, Free }
        private readonly FreeKnotSession _game;
        private readonly TraceStep _trace;
        private float _elapsed;
        public Action Current { get; private set; }
        public bool Locked => Current != Action.Free;
        public int PointsShown { get; private set; }

        public EchoPractice(FreeKnotSession game, TraceStep trace)
        {
            _game = game;
            _trace = trace;
            _game.FirstLayerSetsPattern = true;
            Replay();
        }

        public void Replay()
        {
            Skip();
            _elapsed = 0;
            PointsShown = 0;
            Current = Action.Demo;
            _game.Grab(_game.End);
        }

        public void Tick(float seconds)
        {
            if (Current != Action.Demo) return;
            _elapsed += seconds;
            int end = System.Math.Min(_trace.points.Count, (int)(_trace.points.Count * _elapsed / 2f));
            while (PointsShown < end && _game.Holding)
                _game.Move(_trace.points[PointsShown++]);
            if (_game.Waiting) Current = Action.Over;
            else if (!_game.Holding || PointsShown == _trace.points.Count) Skip();
        }

        public void Skip()
        {
            _game.Reset();
            _game.SetAutomatic(false);
            Current = Action.Free;
        }

        public void Continue()
        {
            if (Current == Action.Continue) Current = Action.Free;
        }

        public void Act(Action action)
        {
            if (Locked && action != Current) return;
            if (action == Action.Undo) _game.Undo();
            else if (action == Action.Over || action == Action.Under) _game.Choose(action == Action.Over);
            if (Current == Action.Over) Current = Action.Undo;
            else if (Current == Action.Undo) Current = Action.Under;
            else if (Current == Action.Under) Current = Action.Continue;
        }
    }
}
