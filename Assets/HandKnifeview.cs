using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class HandKnifeView : MonoBehaviour
{
    [Header("Referencias")]
    public Image handImage;                 // la imagen de la mano en el Canvas
    public ThirdPersonCamera cameraRig;     // opcional: muestra la mano solo en primera persona

    [Header("Sprites")]
    public Sprite idleSprite;               // opcional; si está vacío usa el primer sprite del ataque
    public Sprite[] attackFrames;           // tus 3 sprites, en orden

    [Header("Animación de ataque")]
    public float frameTime = 0.08f;         // segundos que dura cada sprite
    public float attackCooldown = 0.15f;    // pausa antes de poder atacar otra vez
    public int attackMouseButton = 0;       // 0 = clic izquierdo

    [Header("Balanceo al caminar")]
    public float bobAmount = 12f;
    public float bobSpeed = 9f;

    public bool IsAttacking { get; private set; }

    RectTransform rect;
    Vector2 basePosition;
    CharacterController playerController;
    float bobTimer;

    void Awake()
    {
        if (handImage == null) handImage = GetComponent<Image>();
        if (handImage == null)
        {
            Debug.LogError("HandKnifeView: falta asignar la imagen de la mano (Hand Image).");
            enabled = false;
            return;
        }

        rect = handImage.rectTransform;
        basePosition = rect.anchoredPosition;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerController = p.GetComponent<CharacterController>();

        ShowIdle();
    }

    void Update()
    {
        handImage.enabled = cameraRig == null || cameraRig.firstPerson;

        if (Input.GetMouseButtonDown(attackMouseButton))
            PlayAttack();

        UpdateBob();
    }

    // Se puede llamar desde otros scripts (por ejemplo, al eliminar a un guardia)
    public void PlayAttack()
    {
        if (IsAttacking || attackFrames == null || attackFrames.Length == 0) return;
        StartCoroutine(AttackRoutine());
    }

    IEnumerator AttackRoutine()
    {
        IsAttacking = true;

        foreach (Sprite frame in attackFrames)
        {
            handImage.sprite = frame;
            yield return new WaitForSeconds(frameTime);
        }

        ShowIdle();
        yield return new WaitForSeconds(attackCooldown);
        IsAttacking = false;
    }

    void ShowIdle()
    {
        if (idleSprite != null) handImage.sprite = idleSprite;
        else if (attackFrames != null && attackFrames.Length > 0) handImage.sprite = attackFrames[0];
    }

    void UpdateBob()
    {
        Vector2 target = basePosition;

        if (playerController != null && !IsAttacking)
        {
            Vector3 v = playerController.velocity;
            v.y = 0f;
            float speed = v.magnitude;

            if (speed > 0.1f)
            {
                bobTimer += Time.deltaTime * bobSpeed * Mathf.Clamp(speed / 3f, 0.6f, 2f);
                target += new Vector2(Mathf.Cos(bobTimer * 0.5f) * bobAmount,
                                      Mathf.Sin(bobTimer) * bobAmount * 0.6f);
            }
        }

        rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, target, 12f * Time.deltaTime);
    }
}