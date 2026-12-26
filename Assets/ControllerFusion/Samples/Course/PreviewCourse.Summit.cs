using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        private const float SummitStart = -208, SummitHeight = 4;
        private GameObject summitRoot;

        private void SelectSummit(bool enabled)
        {
            if (enabled && !summitRoot)
            {
                summitRoot = new GameObject("Summit / upper district");
                summitRoot.transform.SetParent(circuitRoot.transform, false);
                // Collect the new decks, including the markers created by Deck and Crossbar.
                Transform parent = circuitRoot.transform;
                int first = parent.childCount;
                BuildSummit();
                while (parent.childCount > first)
                    parent.GetChild(first).SetParent(summitRoot.transform, false);
            }
            if (summitRoot) summitRoot.SetActive(enabled);
        }

        private void BuildSummit()
        {
            void Stripe(float x, float y, float z, float width, Color color) =>
                Mark(Block("Takeoff",x,y+.012f,z,width,.016f,.8f),color);
            void Beam(int slot, float y, float z, float width)
            {
                var beam = Block("Undercut",0,y+1.47f,z,width,.54f,2.6f);
                slideBeams[slot] = beam.GetComponent<Renderer>();
                Tint(beam,Ice);
                Stripe(0,y,z-4,width,Ice);
            }

            // Above the city. A low hurdle precedes the first break in the roof.
            Deck(-216,-182,SummitHeight,12);
            Tint(Block("Parapet",0,4.45f,SkylineLayout.SummitRail,10,.9f,.42f),Gold);
            Stripe(0,4,-184,12,Gold);

            // A shared approach opens to the right. The upper lane clears the beam
            // and drops back onto the broad collector before the crossbars.
            Deck(-178.5f,-139,3,8);
            Tint(Block("Apron",7,2,-168.75f,6,2,19.5f),Ink);
            Tint(Block("High route",7,3.25f,-149,6,4.5f,20),Ink);
            Stripe(7,3,-163,6,Gold);
            Mark(Block("High lip",7,5.39f,-159.015f,6,.18f,.025f),Ice);
            for (int i=0;i<4;i++)
                Mark(Block("Return",7-i*.7f,5.51f,-152+i*4,1.6f,.012f,.25f),Ice);
            Beam(1,3,SkylineLayout.SummitBeam,8);
            Deck(-139,-123,3,20);
            Deck(-123,-113,3,10);
            Stripe(0,3,-115.5f,10,Gold);

            // Same takeoff and pitch as the opening pair, with a free exit over the void.
            Crossbar(SkylineLayout.SummitBar,5.36f).ForwardLink = Crossbar(-98.2f,6.67f);
            Deck(-87,-47,4.5f,14);
            Tint(Block("Crown rail",0,4.95f,SkylineLayout.CrownRail,12,.9f,.42f),Gold);
            Stripe(0,4.5f,-49,14,Gold);

            Deck(SkylineLayout.LowerDeck,-12,2,8);
            Beam(2,2,SkylineLayout.LowerBeam,8);
            Stripe(0,2,-14,8,Gold);

            // Alternating fins give near-field motion cues. Keep the valley open
            // and the distant towers below the silhouette of the playable bars.
            for (int i=0;i<12;i++)
            {
                float z=-212+16*i;
                float side=i%2==0 ? -1 : 1;
                float x=side*(i%3==0 ? 35 : 24);
                float top= z > -122 && z < -80 ? -4 : 9+i%4*5;
                Mark(Block("Buttress",x,top-29,z,12,58,12),Ink);
                Mark(Block("Cornice",x,top,z,12.4f,.6f,12.4f),Ice);
                Mark(Block("Facade",x-side*6.04f,top-12,z,.08f,23,1.2f),Color.white);
            }
            for (int i=0;i<4;i++)
            {
                float z=-44+i*8;
                float x=i%2==0 ? -6 : 6;
                Tint(Block("Spine fin",x,1,z,.6f,12,5),Ink);
                Mark(Block("Fin edge",x,3,z-2.52f,.62f,7,.04f),Ice);
            }
        }
    }
}
