using UnityEditor;
using UnityEngine.UIElements;
using VisualScript.Runtime;
using MessagesVS.Runtime;
using MessageAsset = MessagesVS.Runtime.Message;
using VisualScript.Editor;

namespace MessagesVS.Editor
{
    [CustomEditor(typeof(MessageAsset), true)]
    public class MessageEditor : UnityEditor.Editor
    {
        private const string MENU_NOTE = "CONTEXT/Message/" + NoteWindow.MENU_NAME;

        public override VisualElement CreateInspectorGUI()
        {
            VisualElement root = new VisualElement();

            root.Add(Space.CreateSmaller());
            root.Add(new NoteElement(this.serializedObject.FindProperty("m_Note")));
            root.Add(new MessageParameterListElement(this.serializedObject.FindProperty("m_Parameters")));

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Label listening = new Label { style = { marginTop = 6, marginLeft = 3 } };
                MessageAsset message = this.target as MessageAsset;

                void Refresh()
                {
                    int count = MessageHub.CountTriggers(message);
                    listening.text = count == 1 ? "1 trigger is listening" : $"{count} triggers are listening";
                }

                Refresh();
                listening.schedule.Execute(Refresh).Every(500);
                root.Add(listening);
            }

            return root;
        }

        // CONTEXT MENU: --------------------------------------------------------------------------

        [MenuItem(MENU_NOTE, true)]
        private static bool CanEditNote(MenuCommand menuCommand)
        {
            return NoteWindow.CanEdit(menuCommand.context);
        }

        [MenuItem(MENU_NOTE)]
        private static void EditNote(MenuCommand menuCommand)
        {
            NoteWindow.Edit(menuCommand.context);
        }
    }
}
