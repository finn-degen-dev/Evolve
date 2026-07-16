using UnityEngine;

[CreateAssetMenu(fileName = "New Flora Profile", menuName = "Evolve/Flora Profile")]
public class FloraProfile : ScriptableObject
{
    public string ProfileName;
    public Texture2D BaseTexture;
    public Vector2 TextureScale = new Vector2(1, 1);
}
