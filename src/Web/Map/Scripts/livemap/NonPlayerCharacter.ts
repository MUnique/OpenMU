import * as THREE from "three";
import { Attackable, attackableAlphaMapTexture, attackableAlphaTest } from "./Attackable";
import { NpcData } from "./Types";

/*
 * NpcObjectKind enum (matching the C# enum values).
 */
enum NpcObjectKind {
    Monster = 0,
    PassiveNpc = 1,
    Guard = 2,
    Trap = 3,
    Gate = 4,
    Statue = 5,
    SoccerBall = 6,
    Destructible = 7,
}

const enum NpcColors {
    Monster = 0xC85050,
    Passive = 0x5050C8,
    Default = 0xC8C850,
}

export class NonPlayerCharacter extends Attackable<NpcData> {
    private static readonly size: number = 4;
    private static defaultGeometry: THREE.Geometry = new THREE.BoxGeometry(
        NonPlayerCharacter.size,
        NonPlayerCharacter.size,
        NonPlayerCharacter.size);

    private static getColorForObjectKind(kind: NpcObjectKind): number {
        switch (kind) {
            case NpcObjectKind.Monster:
                return NpcColors.Monster;
            case NpcObjectKind.PassiveNpc:
            case NpcObjectKind.Guard:
                return NpcColors.Passive;
            default:
                return NpcColors.Default;
        }
    }

    constructor(data: NpcData) {
        const color = NonPlayerCharacter.getColorForObjectKind(data.npcObjectKind);
        super(
            data,
            NonPlayerCharacter.defaultGeometry,
            new THREE.MeshBasicMaterial({
                alphaMap: attackableAlphaMapTexture,
                alphaTest: attackableAlphaTest,
                color,
                transparent: true,
            }),
        );
    }

    /**
     * Gets whether this NPC is a monster, the only kind of NPC the object filter applies to.
     * @returns True if it's a monster; false for merchants, guards, gates and the like.
     */
    public isMonster(): boolean {
        return this.data.npcObjectKind === NpcObjectKind.Monster;
    }
};
