using Unity.Collections;
using UnityEngine;

using MudBun;

public class RaycastsMain : MonoBehaviour
{
  public MudRenderer Renderer;
  public GameObject Cube;
  private GameObject[] m_aCube;
  private Sdf.EvalJobHandle m_hJob;

  private NativeArray<Sdf.Ray> m_aRay;
  private NativeArray<Sdf.Contact> m_aContact;

  private static readonly int N = 6;

  private void Start()
  {
    if (Cube == null)
      return;

    m_aCube = new GameObject[N * N];
    for (int i = 0; i < N; ++i)
    {
      for (int j = 0; j < N; ++j)
      {
        var cube = Instantiate(Cube);
        cube.transform.position = new Vector3(-0.7f + 0.28f * i, 2.0f, -0.7f + 0.28f * j);
        m_aCube[i * N + j] = cube;
      }
    }
  }

  private void OnDisable()
  {
    if (!m_hJob.Valid)
      return;

    m_hJob.Complete();
    m_aRay.Dispose();
    m_aContact.Dispose();
    m_hJob.Invalidate();
  }

  private void KickJob()
  {
    if (Renderer == null)
      return;

    if (m_aCube == null)
      return;

    m_aRay = new NativeArray<Sdf.Ray>(m_aCube.Length, Allocator.TempJob);
    m_aContact = new NativeArray<Sdf.Contact>(m_aCube.Length, Allocator.TempJob);

    for (int i = 0; i < m_aCube.Length; ++i)
    {
      var ray = new Sdf.Ray();
      var cube = m_aCube[i];
      ray.From = cube.transform.position;
      ray.From.y = 3.0f;
      ray.Direction = Vector3.down;
      ray.MaxDistance = 5.0f;
      m_aRay[i] = ray;
    }

    m_hJob = Renderer.RaycastAsync(m_aRay, m_aContact, false);
  }

  private void GatherJob()
  {
    if (!m_hJob.Valid)
      return;

    m_hJob.Complete();

    for (int i = 0; i < m_aCube.Length; ++i)
    {
      var cube = m_aCube[i];
      var contact = m_aContact[i];
      cube.transform.position = contact.Position + 0.2f * Vector3.up;
      cube.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.back, contact.Normal).normalized, contact.Normal);
    }

    m_aRay.Dispose();
    m_aContact.Dispose();
    m_hJob.Invalidate();
  }

  // Update is called once per frame
  void Update()
  {
    GatherJob();
    KickJob();
  }
}
