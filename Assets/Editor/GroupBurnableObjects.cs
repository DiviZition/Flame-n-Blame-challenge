#if UNITY_EDITOR

using Flame_n_Blame_Challenge.Adapters;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class GroupBurnableObjects : EditorWindow
{
    private List<GameObject> objects = new List<GameObject>();
    private string groupName = "";
    private Vector2 scrollPos;
    private bool isDraggingOver = false;

    [MenuItem("Tools/Group Burnable Objects")]
    public static void ShowWindow()
    {
        GetWindow<GroupBurnableObjects>("Group Burnable");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Объекты для группировки", EditorStyles.boldLabel);

        // ===== Drop Zone =====
        Rect dropArea = GUILayoutUtility.GetRect(0, 80, GUILayout.ExpandWidth(true));

        // Рисуем красивую зону
        GUIStyle boxStyle = new GUIStyle(EditorStyles.helpBox);
        boxStyle.alignment = TextAnchor.MiddleCenter;
        boxStyle.fontSize = 13;

        Color oldColor = GUI.backgroundColor;
        if (isDraggingOver)
            GUI.backgroundColor = new Color(0.3f, 0.7f, 1f, 0.6f);

        GUI.Box(dropArea, isDraggingOver ? "Отпусти объекты здесь" : "Перетащи объекты сюда\n(можно сразу несколько)", boxStyle);
        GUI.backgroundColor = oldColor;

        HandleDragAndDrop(dropArea);

        EditorGUILayout.Space(6);

        // ===== Список объектов =====
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos, GUILayout.Height(180));

        if (objects.Count == 0)
        {
            EditorGUILayout.HelpBox("Список пуст", MessageType.None);
        }
        else
        {
            for (int i = 0; i < objects.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();

                objects[i] = (GameObject)EditorGUILayout.ObjectField(
                    objects[i],
                    typeof(GameObject),
                    true);

                if (GUILayout.Button("×", GUILayout.Width(24), GUILayout.Height(18)))
                {
                    objects.RemoveAt(i);
                    GUIUtility.ExitGUI();
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        EditorGUILayout.EndScrollView();

        // Кнопка добавить пустой слот (на всякий случай)
        if (GUILayout.Button("+ Добавить слот вручную"))
        {
            objects.Add(null);
        }

        EditorGUILayout.Space(12);

        // Название группы
        groupName = EditorGUILayout.TextField("Название группы", groupName);

        EditorGUILayout.Space(10);

        // Кнопки
        EditorGUILayout.BeginHorizontal();

        GUI.enabled = objects.Count > 0 && !string.IsNullOrWhiteSpace(groupName);
        if (GUILayout.Button("Собрать", GUILayout.Height(32)))
        {
            Collect();
        }
        GUI.enabled = true;

        if (GUILayout.Button("Очистить", GUILayout.Height(32)))
        {
            objects.Clear();
            groupName = "";
            Repaint();
        }

        EditorGUILayout.EndHorizontal();

        // Подсказка
        EditorGUILayout.Space(10);
        EditorGUILayout.HelpBox(
            "1. Перетащи объекты из Hierarchy в синюю зону выше\n" +
            "2. Впиши название группы\n" +
            "3. Нажми «Собрать»\n\n" +
            "Скрипт найдёт/создаст родителя → перекинет объекты → " +
            "добавит BurnableShell (если нет) → вызовет OnValidate.",
            MessageType.Info);
    }

    private void HandleDragAndDrop(Rect dropArea)
    {
        Event evt = Event.current;

        // Проверяем, находится ли мышь над зоной
        bool isOver = dropArea.Contains(evt.mousePosition);

        switch (evt.type)
        {
            case EventType.DragUpdated:
                if (isOver)
                {
                    // Разрешаем дроп только если есть GameObject'ы
                    bool hasGameObjects = false;
                    foreach (var obj in DragAndDrop.objectReferences)
                    {
                        if (obj is GameObject)
                        {
                            hasGameObjects = true;
                            break;
                        }
                    }

                    DragAndDrop.visualMode = hasGameObjects
                        ? DragAndDropVisualMode.Copy
                        : DragAndDropVisualMode.Rejected;

                    isDraggingOver = hasGameObjects;
                    evt.Use();
                    Repaint();
                }
                else
                {
                    isDraggingOver = false;
                }
                break;

            case EventType.DragPerform:
                if (isOver)
                {
                    DragAndDrop.AcceptDrag();

                    foreach (var obj in DragAndDrop.objectReferences)
                    {
                        if (obj is GameObject go)
                        {
                            // Не добавляем дубликаты
                            if (!objects.Contains(go))
                            {
                                objects.Add(go);
                            }
                        }
                    }

                    isDraggingOver = false;
                    evt.Use();
                    Repaint();
                }
                break;

            case EventType.DragExited:
                isDraggingOver = false;
                Repaint();
                break;
        }
    }

    private void Collect()
    {
        objects.RemoveAll(go => go == null);

        if (objects.Count == 0)
        {
            Debug.LogWarning("[GroupBurnable] Список объектов пуст.");
            return;
        }

        if (string.IsNullOrWhiteSpace(groupName))
        {
            Debug.LogWarning("[GroupBurnable] Название группы не указано.");
            return;
        }

        Undo.SetCurrentGroupName($"Group Burnable → {groupName}");
        int undoGroup = Undo.GetCurrentGroup();

        // Ищем / создаём родителя
        GameObject parent = GameObject.Find(groupName);

        if (parent == null)
        {
            parent = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(parent, "Create Group Parent");
            Debug.Log($"[GroupBurnable] Создан новый родитель: {groupName}");
        }
        else
        {
            Debug.Log($"[GroupBurnable] Найден существующий родитель: {groupName}");
        }

        int addedCount = 0;

        foreach (var go in objects)
        {
            if (go == null) continue;

            // Перекидываем под родителя
            Undo.SetTransformParent(go.transform, parent.transform, "Reparent Object");

            // Добавляем компонент, если его нет
            var shell = go.GetComponent<BurnableShell>();
            if (shell == null)
            {
                shell = Undo.AddComponent<BurnableShell>(go);
                addedCount++;
            }

            ForceOnValidate(shell);
        }

        Undo.CollapseUndoOperations(undoGroup);

        Debug.Log($"[GroupBurnable] Готово. Объектов: {objects.Count}, добавлено BurnableShell: {addedCount}");
    }

    private void ForceOnValidate(BurnableShell component)
    {
        if (component == null) return;

        var method = typeof(BurnableShell).GetMethod(
            "OnValidate",
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Public);

        if (method != null)
        {
            method.Invoke(component, null);
        }
        else
        {
            EditorUtility.SetDirty(component);
        }
    }
}

#endif