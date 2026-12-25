using UnityEditor;
using UnityEngine;

namespace SAS.StateMachineGraph.Editor
{
    [CustomEditor(typeof(StateMachineModel))]
    public class StateMachineModelInspector : UnityEditor.Editor
    {
#if STATE_MACHINE_DEBUG
        private readonly StateMachineDebugInspector _debugInspector = new();
#endif
        private bool IsReadOnlyTarget => StateMachineEditorWindow.IsReadOnlyMode || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(target));

        protected override void OnHeaderGUI()
        {
            using (new EditorGUI.DisabledScope(IsReadOnlyTarget))
            {
                base.OnHeaderGUI();

                var curName = EditorGUI.DelayedTextField(new Rect(50, 30, EditorGUIUtility.currentViewWidth - 60, EditorGUIUtility.singleLineHeight), new GUIContent("State Machine Name"), target.name);
                if (curName != target.name)
                {
                    ((StateMachineModel)target).Rename(curName);
                    Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(target));
                }
            }
        }

        public override void OnInspectorGUI()
        {
            var runtimeStateMachineController = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(target)) as RuntimeStateMachineController;
#if STATE_MACHINE_DEBUG
            _debugInspector.DrawForNode((StateMachineModel)target, runtimeStateMachineController);
#else
            StateMachineDebugInspector.DrawForNode((StateMachineModel)target, runtimeStateMachineController);
#endif
        }

#if STATE_MACHINE_DEBUG
        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying && StateMachineDebugSession.Instance.IsEnabled;
#endif
    }
}
