#if STATE_MACHINE_DEBUG
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace SAS.StateMachineGraph.Editor
{
    internal sealed class StateMachineDebugValueInspector
    {
        private const int MaxDepth = 5;
        private const int MaxItems = 32;
        private static readonly Dictionary<Type, FieldInfo[]> FieldsByType = new();
        private readonly HashSet<string> _expanded = new();
        private readonly HashSet<string> _editable = new();

        internal void Reset()
        {
            _expanded.Clear();
            _editable.Clear();
        }

        internal void Draw(object instance, string path)
        {
            if (instance == null || (instance is UnityEngine.Object missing && missing == null))
            {
                EditorGUILayout.LabelField("Runtime instance unavailable", EditorStyles.miniLabel);
                return;
            }

            var type = instance.GetType();
            EditorGUILayout.LabelField(new GUIContent(type.Name, type.FullName), EditorStyles.miniBoldLabel);
            if (instance is UnityEngine.Object reference)
                DrawReference("Object", reference);

            bool canEdit = EditorApplication.isPlaying &&
                           (instance is not UnityEngine.Object unityObject || !EditorUtility.IsPersistent(unityObject));
            bool editable = canEdit && EditorGUILayout.ToggleLeft(
                new GUIContent("Edit live fields", "Edit this runtime instance's writable fields"),
                _editable.Contains(path), EditorStyles.miniLabel);
            if (editable)
                _editable.Add(path);
            else
                _editable.Remove(path);

            var parents = new List<object> { instance };
            DrawFields(instance, path, 0, parents, editable);
        }

        private void DrawFields(object instance, string path, int depth, List<object> parents, bool editable = false)
        {
            var fields = GetFields(instance.GetType());
            if (fields.Length == 0)
            {
                EditorGUILayout.LabelField("No inspectable fields", EditorStyles.miniLabel);
                return;
            }

            foreach (FieldInfo field in fields)
            {
                string fieldPath = $"{path}/{field.DeclaringType.FullName}.{field.Name}";
                string label = GetFieldLabel(field);
                object value;
                try
                {
                    value = field.GetValue(instance);
                }
                catch (Exception)
                {
                    DrawText(label, "Unavailable");
                    continue;
                }

                if (editable && !field.IsInitOnly)
                {
                    EditorGUI.BeginChangeCheck();
                    bool handled = TryDrawEditable(label, field.FieldType, value, out var newValue);
                    bool changed = EditorGUI.EndChangeCheck();
                    if (handled && changed)
                    {
                        try
                        {
                            field.SetValue(instance, newValue);
                        }
                        catch (Exception error)
                        {
                            EditorGUILayout.HelpBox(error.Message, MessageType.Warning);
                        }
                    }
                    if (handled)
                        continue;
                }

                DrawValue(label, fieldPath, value, depth, parents);
            }
        }

        private void DrawValue(string label, string path, object value, int depth, List<object> parents)
        {
            if (value == null || (value is UnityEngine.Object missing && missing == null))
            {
                DrawText(label, "null");
                return;
            }

            if (value is UnityEngine.Object reference && reference is not ScriptableObject)
            {
                DrawReference(label, reference);
                return;
            }

            var type = value.GetType();
            if (TryFormatScalar(value, type, out string text))
            {
                DrawText(label, text);
                return;
            }

            string description = value is ICollection collection ? $"{type.Name}, {collection.Count}" :
                value is ScriptableObject asset ? asset.name : type.Name;
            if (depth >= MaxDepth)
            {
                DrawText(label, description);
                return;
            }

            if (parents.Exists(parent => ReferenceEquals(parent, value)))
            {
                DrawText(label, $"{description} (parent reference)");
                return;
            }

            if (!EditorGUILayout.Foldout(_expanded.Contains(path), $"{label}  \u00b7  {description}", true))
            {
                _expanded.Remove(path);
                return;
            }

            _expanded.Add(path);
            parents.Add(value);
            using (new EditorGUI.IndentLevelScope())
            {
                if (value is IDictionary dictionary)
                {
                    int index = 0;
                    foreach (DictionaryEntry entry in dictionary)
                    {
                        if (index >= MaxItems)
                            break;

                        string key = entry.Key != null && TryFormatScalar(entry.Key, entry.Key.GetType(), out string formatted)
                            ? formatted : $"Entry {index}";
                        DrawValue(key, $"{path}/{index}", entry.Value, depth + 1, parents);
                        index++;
                    }
                    DrawCollectionLimit(dictionary.Count);
                }
                else if (value is IList list)
                {
                    int index = 0;
                    foreach (var item in list)
                    {
                        if (index >= MaxItems)
                            break;
                        DrawValue($"[{index}]", $"{path}/{index}", item, depth + 1, parents);
                        index++;
                    }
                    DrawCollectionLimit(list.Count);
                }
                else
                {
                    if (value is ScriptableObject config)
                        DrawReference("Asset", config);
                    DrawFields(value, path, depth + 1, parents);
                }
            }
            parents.RemoveAt(parents.Count - 1);
        }

        internal static void DrawText(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(label);
                EditorGUILayout.SelectableLabel(value, EditorStyles.miniLabel,
                    GUILayout.Height(EditorGUIUtility.singleLineHeight), GUILayout.MinWidth(0f));
            }
        }

        private static void DrawReference(string label, UnityEngine.Object reference)
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField(label, reference, reference.GetType(), true);
        }

        private static void DrawCollectionLimit(int count)
        {
            if (count == 0)
                EditorGUILayout.LabelField("Empty", EditorStyles.miniLabel);
            else if (count > MaxItems)
                EditorGUILayout.LabelField($"Showing {MaxItems} of {count}", EditorStyles.miniLabel);
        }

        private static FieldInfo[] GetFields(Type type)
        {
            if (FieldsByType.TryGetValue(type, out var fields))
                return fields;

            var result = new List<FieldInfo>();
            for (var level = type; level != null && level != typeof(object) && level != typeof(ValueType) &&
                 level != typeof(UnityEngine.Object) && level != typeof(ScriptableObject) &&
                 level != typeof(MonoBehaviour) && level != typeof(Behaviour) && level != typeof(Component); level = level.BaseType)
            {
                foreach (var field in level.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                      BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(Delegate).IsAssignableFrom(field.FieldType))
                        result.Add(field);
                }
            }

            fields = result.ToArray();
            FieldsByType.Add(type, fields);
            return fields;
        }

        private static string GetFieldLabel(FieldInfo field)
        {
            string name = field.Name;
            int bracket = name.IndexOf('>');
            return ObjectNames.NicifyVariableName(name.StartsWith("<", StringComparison.Ordinal) && bracket > 1
                ? name.Substring(1, bracket - 1) : name);
        }

        private static bool TryFormatScalar(object value, Type type, out string text)
        {
            switch (value)
            {
                case string str: text = str; return true;
                case float number: text = number.ToString("R", CultureInfo.InvariantCulture); return true;
                case double number: text = number.ToString("R", CultureInfo.InvariantCulture); return true;
                case Vector2 or Vector3 or Vector4 or Vector2Int or Vector3Int or Quaternion or Color or Color32 or Rect or RectInt or Bounds:
                    text = value.ToString();
                    return true;
            }
            if (type.IsPrimitive || type.IsEnum || type == typeof(decimal))
            {
                text = Convert.ToString(value, CultureInfo.InvariantCulture);
                return true;
            }

            text = null;
            return false;
        }

        private static bool TryDrawEditable(string label, Type type, object value, out object edited)
        {
            if (type == typeof(bool)) edited = EditorGUILayout.Toggle(label, (bool)value);
            else if (type == typeof(int)) edited = EditorGUILayout.IntField(label, (int)value);
            else if (type == typeof(float)) edited = EditorGUILayout.FloatField(label, (float)value);
            else if (type == typeof(double)) edited = EditorGUILayout.DoubleField(label, (double)value);
            else if (type == typeof(string)) edited = EditorGUILayout.TextField(label, value as string ?? "");
            else if (type.IsEnum) edited = EditorGUILayout.EnumPopup(label, (Enum)value);
            else if (type == typeof(Vector2)) edited = EditorGUILayout.Vector2Field(label, (Vector2)value);
            else if (type == typeof(Vector3)) edited = EditorGUILayout.Vector3Field(label, (Vector3)value);
            else if (type == typeof(Color)) edited = EditorGUILayout.ColorField(label, (Color)value);
            else if (typeof(UnityEngine.Object).IsAssignableFrom(type))
                edited = EditorGUILayout.ObjectField(label, value as UnityEngine.Object, type, true);
            else
            {
                edited = null;
                return false;
            }
            return true;
        }
    }
}
#endif
