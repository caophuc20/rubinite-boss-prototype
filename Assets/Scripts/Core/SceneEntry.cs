using UnityEngine;

/// <summary>
/// On Systems. Places the player at the spawn point handed over by TravelService (Default otherwise),
/// snaps the camera, shows the map banner and tells TravelService the scene is ready (fade-in).
/// </summary>
[DefaultExecutionOrder(-50)]
public class SceneEntry : MonoBehaviour
{
    public string mapTitle;
    public Transform player;
    public CameraFollow2D follow;
    public MapBanner banner;

    void Awake()
    {
        string id = TravelService.ConsumePendingSpawnId() ?? SpawnPoint.DefaultId;
        var spawn = SpawnPoint.Find(id);
        if (spawn == null) spawn = SpawnPoint.Find(SpawnPoint.DefaultId);
        if (spawn == null || player == null) return;
        Vector2 pos = spawn.transform.position;
        player.position = new Vector3(pos.x, pos.y, player.position.z);
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null) rb.position = pos;
    }

    void Start()
    {
        if (follow != null) follow.SnapToTarget();
        if (banner != null) banner.Show(mapTitle);
        TravelService.NotifyArrived();
    }
}
