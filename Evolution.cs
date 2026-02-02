using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Evolution : MonoBehaviour
{
    [Header("Settings")]
    public int creatureAmount;
    public int generationTime;
    public float modifyRange;
    public float laserSpeed;
    public int tournamentPool;
    public int hardMutationChance = 20;
    public int randomMutationChance = 10;

    [Header("Script variables")]
    public GameObject creature;
    public GameObject laser;

    // AI variables
    List<float> bestFitnesses = new List<float>();
    List<List<List<float>>> bestWeights = new List<List<List<float>>>();
    List<List<List<float>>> bestBiases = new List<List<List<float>>>();

    float eliteFitness;
    List<List<float>> eliteWeights = new List<List<float>>();
    List<List<float>> eliteBiases = new List<List<float>>();

    List<GameObject> currentGeneration = new List<GameObject>();
    float timer = 0f;
    int generation = 0;

    void Start()
    {
        SpawnCreatures();
    }

    void Update()
    {
        timer += Time.deltaTime;

        laser.transform.position += Vector3.right * laserSpeed * Time.deltaTime;

        bool creatureAlive = false;
        foreach (var creature in currentGeneration)
        {
            if (creature.activeInHierarchy == true)
            {
                creatureAlive = true;
                break;
            }
        }

        if (timer >= generationTime || !creatureAlive)
        {
            timer = 0f;
            generation += 1;
            laser.transform.position = new Vector3(-10, 0, 0);

            FindBestCreature();
            SpawnCreatures();
            Debug.Log("Elite fitness: " + eliteFitness + "  -  Generation: " + generation);
        }
    }

    void FindBestCreature()
    {
        bestWeights.Clear();
        bestBiases.Clear();
        bestFitnesses.Clear();
        for (int i = 0; i < tournamentPool; i++)
        {
            bestFitnesses.Add(0);
            bestWeights.Add(new List<List<float>>());
            bestBiases.Add(new List<List<float>>());
            foreach (GameObject creature in currentGeneration)
            {
                Creature creatureScript = creature.GetComponent<Creature>();
                float fitness = creatureScript.body.transform.position.x - creatureScript.fitnessPenalty;
                if (fitness > bestFitnesses[i] && !bestFitnesses.Contains(fitness))
                {
                    bestFitnesses[i] = fitness;
                    bestWeights[i] = creatureScript.weights;
                    bestBiases[i] = creatureScript.biases;
                }
                if (bestFitnesses[i] > eliteFitness)
                {
                    eliteFitness = bestFitnesses[i];
                    eliteWeights = bestWeights[i];
                    eliteBiases = bestBiases[i];
                }
            }
        }
    }

    void SpawnCreatures()
    {
        foreach (GameObject creature in currentGeneration)
        {
            Destroy(creature);
        }
        currentGeneration.Clear();
        for (int i = 0; i < creatureAmount; i++)
        {
            GameObject instance = Instantiate(creature, transform.position, transform.rotation);
            Creature creatureScript = instance.GetComponent<Creature>();

            foreach (GameObject other in currentGeneration)
            {
                Creature otherCreature = other.GetComponent<Creature>();
                IgnoreBetweenCreatures(creatureScript, otherCreature);
            }

            int roll = Random.Range(1, 100);
            if (i != 0)
            {
                if (roll <= hardMutationChance)
                {
                    creatureScript.modifyRange = modifyRange * 5;
                }
                else
                {
                    creatureScript.modifyRange = modifyRange;
                }
            }

            if (bestWeights.Count > 0 && !(roll > hardMutationChance && roll <= hardMutationChance + randomMutationChance))
            {
                if (i == 0)
                {
                    creatureScript.weights = DeepCopy(eliteWeights);
                    creatureScript.biases = DeepCopy(eliteBiases);
                }
                else
                {
                    int roll2 = Random.Range(0, tournamentPool);
                    creatureScript.weights = DeepCopy(bestWeights[roll2]);
                    creatureScript.biases = DeepCopy(bestBiases[roll2]);
                }
            }

            creatureScript.SetupNetwork();

            currentGeneration.Add(instance);
        }
    }

    List<List<float>> DeepCopy(List<List<float>> source)
    {
        List<List<float>> copy = new List<List<float>>(source.Count);
        foreach (var layer in source)
        {
            copy.Add(new List<float>(layer));
        }
        return copy;
    }

    void IgnoreBetweenCreatures(Creature a, Creature b)
    {
        foreach (Collider2D colA in a.colliders)
        {
            foreach (Collider2D colB in b.colliders)
            {
                Physics2D.IgnoreCollision(colA, colB, true);
            }
        }
    }
}