using System;
using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion
{
    [Serializable]
    public class PlayerIdelData
    {
        [field: SerializeField]public List<PlayerCameraRecenteringData> BackwardsCameraRecenteringData { get; private set; }


    }
}
