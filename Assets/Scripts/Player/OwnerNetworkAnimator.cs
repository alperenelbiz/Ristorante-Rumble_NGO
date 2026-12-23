using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace RistoranteRumble
{
    public class OwnerNetworkAnimator : NetworkAnimator
    {
        protected override bool OnIsServerAuthoritative()
        {
            return false;
        }
    }
}

