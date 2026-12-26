using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        private void BuildApproach()
        {
            Deck(SkylineLayout.Receiver,layout.Step,.5f,14);
            var beam=Block("Slide beam",0,1.97f,layout.Beam,14,.54f,2.6f);
            slideBeams[0]=beam.GetComponent<Renderer>();
            Tint(beam,Ice);
            Mark(Block("Slide",0,.51f,layout.Beam-4,14,.016f,.72f),Ice);
            Mark(Block("Rise",0,.51f,layout.Step-4,14,.016f,.8f),Gold);

            // The step continues below the lower deck so its face is a real climb target.
            Tint(Block("Jump platform",0,1,(layout.Step+layout.Edge)*.5f,14,4,layout.Edge-layout.Step),new Color(.32f,.42f,.56f));
            Mark(Block("Lip",0,2.9f,layout.Step-.012f,14,.18f,.02f),Ice);
            Tint(Block("Speed rail",0,Roof+.45f,layout.Rail,12,.9f,.42f),Gold);
            Mark(Block("Gap",0,Roof+.01f,layout.Edge-2,14,.016f,1),Gold);
            Deck(layout.Landing,CliffBar-2,Roof,12);
            Mark(Block("Cliff",0,Roof+.01f,CliffBar-4.5f,12,.016f,.9f),Gold);
        }
    }
}
