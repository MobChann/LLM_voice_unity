using System.Collections.Generic;
using UnityEngine;

public class WallGenerator : MonoBehaviour
{



    public void generate_wall(Scene scene)
    {
        float wall_height = scene.WallHeight.HasValue ? scene.WallHeight.Value : Random.Range(2.5f, 4.5f);

        foreach (var room in scene.Rooms)
        {

            for (int i = 0; i < room.FullVertices.Count; i++)
            {
                Vector2 startPoint = room.FullVertices[i];
                Vector2 endPoint = room.FullVertices[(i + 1) % room.FullVertices.Count];
            }

        }
        

    }

}



[System.Serializable] 
public class Scene
{
    public string Query;
    public float? WallHeight;
    public List<Room> Rooms;
};

[System.Serializable]
public class WallMaterial
{
    public string Name { get; set; }
    public string Color { get; set; }
};

[System.Serializable]
public class Room
{
    public string Id {  get; set; }
    public List<Vector2> FullVertices;
    public WallMaterial WallMaterial;

}