using System;
using UnityEngine;

namespace Dustland.UI
{
    [Serializable]
    public struct CreditEntry
    {
        public string roleLocalizationKey;
        public string defaultRoleLabel;
        [TextArea(1, 3)]
        public string names;
    }

    /// <summary>
    /// Editable ScriptableObject storing Credits sections (Creator, Development, Graphics, Music, Thanks).
    /// </summary>
    [CreateAssetMenu(fileName = "CreditsData", menuName = "Dustland/UI/Credits Data")]
    public class CreditsDataSO : ScriptableObject
    {
        public CreditEntry[] entries = new[]
        {
            new CreditEntry { roleLocalizationKey = "credits_creator", defaultRoleLabel = "Créateur", names = "LECOMTE Cyril" },
            new CreditEntry { roleLocalizationKey = "credits_music", defaultRoleLabel = "Musique", names = "\"Dust and Steel\"" }
        };
    }
}
