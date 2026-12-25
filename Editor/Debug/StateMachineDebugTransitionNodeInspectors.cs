using UnityEditor;

namespace SAS.StateMachineGraph.Editor
{
    [CustomEditor(typeof(EntryStateModel))]
    internal sealed class EntryStateModelDebugInspector : UnityEditor.Editor
    {
#if STATE_MACHINE_DEBUG
        private readonly StateMachineDebugInspector _debugInspector = new();
#endif

        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(AssetDatabase.GetAssetPath(target))))
                DrawDefaultInspector();
            DrawDebugInspector();
        }

        private void DrawDebugInspector()
        {
            var controller = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(target)) as RuntimeStateMachineController;
#if STATE_MACHINE_DEBUG
            _debugInspector.DrawForNode((EntryStateModel)target, controller);
#else
            StateMachineDebugInspector.DrawForNode((EntryStateModel)target, controller);
#endif
        }

#if STATE_MACHINE_DEBUG
        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying && StateMachineDebugSession.Instance.IsEnabled;
#endif
    }

    [CustomEditor(typeof(ExitStateModel))]
    internal sealed class ExitStateModelDebugInspector : UnityEditor.Editor
    {
#if STATE_MACHINE_DEBUG
        private readonly StateMachineDebugInspector _debugInspector = new();
#endif

        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(AssetDatabase.GetAssetPath(target))))
                DrawDefaultInspector();
            DrawDebugInspector();
        }

        private void DrawDebugInspector()
        {
            var controller = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(target)) as RuntimeStateMachineController;
#if STATE_MACHINE_DEBUG
            _debugInspector.DrawForNode((ExitStateModel)target, controller);
#else
            StateMachineDebugInspector.DrawForNode((ExitStateModel)target, controller);
#endif
        }

#if STATE_MACHINE_DEBUG
        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying && StateMachineDebugSession.Instance.IsEnabled;
#endif
    }
}
