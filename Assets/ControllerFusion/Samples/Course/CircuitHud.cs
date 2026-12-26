using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed class CircuitHud
    {
        private string priorHud;
        private float hudWidth, hudScale;
        private GUIStyle titleStyle, hintStyle;
        private readonly GUIContent titleText = new GUIContent(), hintText = new GUIContent();
        public void Draw(string cue, string label, bool missed)
        {
            if (string.IsNullOrEmpty(label)) return;
            float scale = Mathf.Clamp(Screen.height/800f,.76f,1.8f);
            if (priorHud != label || hudScale != scale || hintText.text != cue)
            {
                priorHud = label;
                hudScale = scale;
                titleText.text = label;
                hintText.text = cue;
                titleStyle ??= new GUIStyle(GUI.skin.label) {fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};
                hintStyle ??= new GUIStyle(GUI.skin.label) {alignment=TextAnchor.MiddleLeft};
                titleStyle.fontSize = Mathf.RoundToInt(19*scale);
                hintStyle.fontSize = Mathf.RoundToInt(15*scale);
                hudWidth = Mathf.Max(titleStyle.CalcSize(titleText).x,hintStyle.CalcSize(hintText).x)+34*scale;
            }
            float x = 26*scale, y = 24*scale, width = hudWidth;
            Color prior = GUI.color;
            GUI.color = new Color(.025f,.055f,.112f,.77f);
            GUI.DrawTexture(new Rect(x,y,width,66*scale),Texture2D.whiteTexture);
            GUI.color = missed ? new Color(1,.48f,.24f) : new Color(.32f,.95f,1);
            GUI.DrawTexture(new Rect(x,y,4*scale,66*scale),Texture2D.whiteTexture);
            GUI.Label(new Rect(x+14*scale,y+3*scale,width,31*scale),titleText,titleStyle);
            GUI.color=Color.white;
            GUI.Label(new Rect(x+14*scale,y+31*scale,width,27*scale),hintText,hintStyle);
            GUI.color=prior;
        }
    }
}
