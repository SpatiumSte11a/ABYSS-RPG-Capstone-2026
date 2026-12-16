
using System;
using UnityEngine;

public class RoomPresetLibraryTester : MonoBehaviour
{
    [SerializeField]
    private RoomPresetLibrary library;

    [SerializeField]
    private int seed = 42;

    [ContextMenu("Test Room Library")]
    public void TestLibrary()
    {
        if (library == null)
        {
            Debug.LogError("Room library is missing!");
            return;
        }

        System.Random rng = new System.Random(seed);

        // Test 1: Left + Right
        RoomPreset room1 = library.GetRandomRoom(
            RoomType.Normal,
            false,
            false,
            true,
            true,
            rng
        );

        if (room1 != null)
            Debug.Log("Test 1 SUCCESS: " + room1.name);
        else
            Debug.LogError("Test 1 FAILED: No matching room.");

        // Test 2: Up + Down
        RoomPreset room2 = library.GetRandomRoom(
            RoomType.Normal,
            true,
            true,
            false,
            false,
            rng
        );

        if (room2 == null)
            Debug.Log("Test 2 SUCCESS: No matching room.");
        else
            Debug.LogWarning("Test 2: Found " + room2.name);
    }
}

