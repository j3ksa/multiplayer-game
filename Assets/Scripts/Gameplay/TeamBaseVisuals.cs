using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Applies blue/red team tint to each player's castle and rooftop tower structures.
    /// </summary>
    public static class TeamBaseVisuals
    {
        public static void ApplyMatchBaseColors()
        {
            Transform blueCastle = TeamVisualUtility.FindCastleRoot(TeamVisualUtility.BlueTeamCastleName);
            Transform redCastle = TeamVisualUtility.FindCastleRoot(TeamVisualUtility.RedTeamCastleName);

            if (blueCastle != null)
            {
                TeamVisualUtility.ApplyTeamTintToHierarchy(blueCastle, NetworkPlayerPresentation.TeamBlue);
            }

            if (redCastle != null)
            {
                TeamVisualUtility.ApplyTeamTintToHierarchy(redCastle, NetworkPlayerPresentation.TeamRed);
            }

            if (blueCastle == null && redCastle == null)
            {
                Debug.LogWarning("[TeamBaseVisuals] No castle roots found; skipping base team colors.");
            }
        }
    }
}