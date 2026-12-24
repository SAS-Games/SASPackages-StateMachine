using UnityEditor;
using UnityEditor.Callbacks;

namespace SAS.StateMachineGraph.Editor
{
    public class StateMachineModelOpenAsset
    {
        [OnOpenAsset(1)]
        public static bool OpenStateMachineGraph(int instanceID, int line)
        {
#if UNITY_6000_3_OR_NEWER
            var selectedObject = EditorUtility.EntityIdToObject(instanceID);
#else
            var selectedObject = EditorUtility.InstanceIDToObject(instanceID);
#endif
            if (selectedObject is not RuntimeStateMachineController stateMachineController)
                return false;

            StateMachineEditorWindow.ShowBehaviourGraphEditor(stateMachineController);
            return true;
        }
    }
}
