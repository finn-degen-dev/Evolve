using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "New Skin Profile", menuName = "Evolve/Skin Profile")]
public class SkinProfile : ScriptableObject
{
    public string ProfileName;
    public Texture2D BaseTexture;
    public Vector2 TextureScale = new Vector2(2, 4);
}
