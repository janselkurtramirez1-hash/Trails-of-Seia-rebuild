using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[Serializable]
public class SkinEntry
{
	public string id = "skin";
	public string displayName = "SKIN";
	public string subtitle = "";
	[TextArea] public string description = "";
	[Tooltip("Rig prefab shown on the card. Leave empty for a locked placeholder.")]
	public GameObject prefab;
	[Tooltip("Animator state played on the card.")]
	public string idleState = "Idle";
	public bool locked;
	public int hp = 200;
}

public static class SkinSelection
{
	private const string Key = "SelectedSkin";

	public static string Id
	{
		get { return PlayerPrefs.GetString(Key, ""); }
		set
		{
			PlayerPrefs.SetString(Key, value);
			PlayerPrefs.Save();
		}
	}
}

public class SkinCard : MonoBehaviour
{
	[NonSerialized] public int index;
	[NonSerialized] public RectTransform rect;
	[NonSerialized] public CanvasGroup group;
	[NonSerialized] public Image glow;
	[NonSerialized] public Camera previewCamera;
}
