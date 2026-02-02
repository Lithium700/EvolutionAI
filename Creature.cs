using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Creature : MonoBehaviour
{
    public float jointPower;

    public float changeInterval = 0.3f;
    public GameObject body;
    public LayerMask groundMask;

    [Header("Neural network")]
    public List<int> hiddenNeurons = new List<int>();

    float timer = 0;
    List<HingeJoint2D> joints;
    List<Vector2> jointLimits = new List<Vector2>();

    [HideInInspector]
    public List<List<float>> weights = new List<List<float>>();
    [HideInInspector]
    public List<List<float>> biases = new List<List<float>>();
    [HideInInspector]
    public float modifyRange = 0f;
    [HideInInspector]
    public Collider2D[] colliders;
    [HideInInspector]
    public float fitnessPenalty = 0f;

    private void Awake()
    {
        joints = new List<HingeJoint2D>(GetComponentsInChildren<HingeJoint2D>());
        colliders = GetComponentsInChildren<Collider2D>();
        GetJointLimits();
    }

    void Start()
    {
        var reporter = body.GetComponent<BodyCollision>();

        reporter.OnCollide += HandleCollision;
        reporter.OnTriggerCollide += HandleTrigger;
    }

    void Update()
    {
        timer += Time.deltaTime;

        if (timer >= changeInterval)
        {
            RunNeuralNetwork(GetInput());

            timer = 0f;
        }
    }

    List<float> GetInput()
    {
        List<float> parameters = new List<float>();
        for (int i = 0; i < joints.Count; i++)
        {
            // Position of joint relative to body (2)
            Vector2 jointPosRelativeToBody = body.transform.InverseTransformPoint(joints[i].transform.TransformPoint(joints[i].anchor));

            float nx = jointLimits[i].x > 0f ? jointPosRelativeToBody.x / jointLimits[i].x : 0f;
            float ny = jointLimits[i].y > 0f ? jointPosRelativeToBody.y / jointLimits[i].y : 0f;

            nx = Mathf.Clamp(nx, -1f, 1f);
            ny = Mathf.Clamp(ny, -1f, 1f);

            Vector2 normalizedJointPos = new Vector2(nx, ny);
            parameters.Add(normalizedJointPos.x);
            parameters.Add(normalizedJointPos.y);


            // Rotation of joint (2)
            float jointAngleRad = joints[i].jointAngle * Mathf.Deg2Rad;

            parameters.Add(Mathf.Sin(jointAngleRad));
            parameters.Add(Mathf.Cos(jointAngleRad));

            // Angular velocity of joint (1)
            Rigidbody2D jointBody = joints[i].attachedRigidbody;
            float normalizedAngularVel = Mathf.Clamp(jointBody.angularVelocity * Mathf.Deg2Rad / 1000, -1f, 1f);

            parameters.Add(normalizedAngularVel);
        }

        // Height of body off of the floor (1)
        parameters.Add(bodyHeight());

        // Rotation of body (2)
        parameters.Add(bodyRotation().x);
        parameters.Add(bodyRotation().y);

        // Body velocity (xy)
        parameters.Add(bodyVelocity().x);
        parameters.Add(bodyVelocity().y);

        // Body angular velocity (1)
        float normalizedBodyAngularVel = Mathf.Clamp(body.GetComponent<Rigidbody2D>().angularVelocity * Mathf.Deg2Rad / 20f, -1f, 1f);
        parameters.Add(normalizedBodyAngularVel);

        return parameters;
    }

    public void SetupNetwork()
    {
        if (weights.Count == 0 && biases.Count == 0) // Create new network
        {
            weights.Add(new List<float>());
            biases.Add(new List<float>());
            if (hiddenNeurons.Count > 0)
            {
                for (int i = 0; i < GetInput().Count * hiddenNeurons[0]; i++)
                {
                    weights[0].Add(Random.Range(-1f, 1f));
                    biases[0].Add(Random.Range(-2f, 2f));
                }
                if (hiddenNeurons.Count > 1)
                {
                    for (int x = 0; x < hiddenNeurons.Count - 1; x++)
                    {
                        weights.Add(new List<float>());
                        for (int i = 0; i < hiddenNeurons[x] * hiddenNeurons[x + 1]; i++)
                        {
                            weights[x + 1].Add(Random.Range(-1f, 1f));
                        }
                    }
                    for (int x = 0; x < hiddenNeurons.Count; x++)
                    {
                        biases.Add(new List<float>());
                        for (int i = 0; i < hiddenNeurons[x]; i++)
                        {
                            biases[x].Add(Random.Range(-2f, 2f));
                        }
                    }
                }
                weights.Add(new List<float>());
                for (int i = 0; i < hiddenNeurons[hiddenNeurons.Count - 1] * joints.Count; i++)
                {
                    weights[weights.Count - 1].Add(Random.Range(-1f, 1f));
                }
                biases.Add(new List<float>());
                for (int i = 0; i < joints.Count; i++)
                {
                    biases[biases.Count - 1].Add(Random.Range(-2f, 2f));
                }
            }
        }
        else // Modify network
        {
            for (int i = 0; i < weights.Count; i++)
            {
                for (int w = 0; w < weights[i].Count; w++)
                {
                    weights[i][w] += Random.Range(-modifyRange, modifyRange);
                }
            }
            for (int i = 0; i < biases.Count; i++)
            {
                for (int b = 0; b < biases[i].Count; b++)
                {
                    biases[i][b] += Random.Range(-modifyRange, modifyRange);
                }
            }
        }
    }

    void RunNeuralNetwork(List<float> input)
    {
        List<List<float>> neurons = new List<List<float>>();

        // first hidden layer (if any)
        if (hiddenNeurons.Count > 0)
        {
            neurons.Add(new List<float>());

            int prevCount = input.Count;

            for (int n = 0; n < hiddenNeurons[0]; n++)
            {
                float sum = biases[0][n];

                for (int i = 0; i < prevCount; i++)
                {
                    // weights[0] is a flat list: neuron n's weights start at n * prevCount
                    sum += input[i] * weights[0][n * prevCount + i];
                }

                neurons[0].Add((float)System.Math.Tanh(sum));
            }

            // remaining hidden layers (if more than 1)
            for (int x = 1; x < hiddenNeurons.Count; x++)
            {
                neurons.Add(new List<float>());

                int prevLayerCount = hiddenNeurons[x - 1];
                int currCount = hiddenNeurons[x];

                for (int n = 0; n < currCount; n++)
                {
                    float sum = biases[x][n];

                    for (int i = 0; i < prevLayerCount; i++)
                    {
                        // weights[x] is flat: neuron n's weights start at n * prevLayerCount
                        sum += neurons[x - 1][i] * weights[x][n * prevLayerCount + i];
                    }

                    neurons[x].Add((float)System.Math.Tanh(sum));
                }
            }
        }

        // output layer
        neurons.Add(new List<float>());

        if (hiddenNeurons.Count > 0)
        {
            int prevLayerIndex = neurons.Count - 2;
            int prevCountForOutput = neurons[prevLayerIndex].Count;
            int outputWeightsLayer = weights.Count - 1;
            int outputBiasesLayer = biases.Count - 1;

            for (int n = 0; n < joints.Count; n++)
            {
                float sum = biases[outputBiasesLayer][n];

                for (int i = 0; i < prevCountForOutput; i++)
                {
                    // weights[outputWeightsLayer] is flat: neuron n's weights start at n * prevCountForOutput
                    sum += neurons[prevLayerIndex][i] * weights[outputWeightsLayer][n * prevCountForOutput + i];
                }

                neurons[neurons.Count - 1].Add((float)System.Math.Tanh(sum));
            }
        }
        else
        {
            // no hidden layers: inputs -> outputs directly
            int prevCountForOutput = input.Count;
            int outputWeightsLayer = weights.Count - 1;
            int outputBiasesLayer = biases.Count - 1;

            for (int n = 0; n < joints.Count; n++)
            {
                float sum = biases[outputBiasesLayer][n];

                for (int i = 0; i < prevCountForOutput; i++)
                {
                    // weights[outputWeightsLayer] is flat: neuron n's weights start at n * prevCountForOutput
                    sum += input[i] * weights[outputWeightsLayer][n * prevCountForOutput + i];
                }

                neurons[neurons.Count - 1].Add((float)System.Math.Tanh(sum));
            }
        }

        // apply outputs to joints
        for (int i = 0; i < joints.Count; i++)
        {
            JointMotor2D motor = joints[i].motor;

            motor.motorSpeed = jointPower * neurons[neurons.Count - 1][i];

            joints[i].motor = motor;
        }
    }


    void GetJointLimits()
    {
        foreach (var joint in joints)
        {
            Vector2 jointPosRelativeToBody = body.transform.InverseTransformPoint(joint.transform.TransformPoint(joint.anchor));
            jointLimits.Add(jointPosRelativeToBody);
        }
    }

    float bodyHeight()
    {
        RaycastHit2D hit = Physics2D.Raycast(body.transform.position, Vector2.down, 10f, groundMask);
        float bodyHeight = (hit.collider != null) ? hit.distance : 10f;
        return Mathf.Clamp01(bodyHeight / 10f);
    }

    Vector2 bodyRotation()
    {
        float bodyRotationDeg = body.transform.eulerAngles.z;
        float bodyRotationRad = bodyRotationDeg * Mathf.Deg2Rad;

        float bodyRotSin = Mathf.Sin(bodyRotationRad);
        float bodyRotCos = Mathf.Cos(bodyRotationRad);

        return new Vector2(bodyRotSin, bodyRotCos);
    }

    Vector2 bodyVelocity()
    {
        Vector2 bodyVel = body.GetComponent<Rigidbody2D>().linearVelocity;
        Vector2 normalizedBodyVel = bodyVel / 20f;
        return new Vector2(Mathf.Clamp(normalizedBodyVel.x, -1f, 1f), Mathf.Clamp(normalizedBodyVel.y, -1f, 1f));
    }

    void HandleCollision(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            fitnessPenalty += 2f;
            gameObject.SetActive(false);
        }
    }

    void HandleTrigger(Collider2D other)
    {
        if (other.CompareTag("Laser"))
        {
            gameObject.SetActive(false);
        }
    }
}
