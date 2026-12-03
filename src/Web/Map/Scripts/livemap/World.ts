import * as THREE from "three";

import { Attacks } from "./Attack";
import { DamageNumbers } from "./DamageNumbers";
import { createTerrainShader } from "./TerrainShader";
import { Player } from "./Player";
import { Attackable, attackableAlphaMapTexture, getDisplayName } from "./Attackable";
import { GameObject } from "./GameObject";
import { NonPlayerCharacter as NPC } from "./NonPlayerCharacter";
import { logDebug } from "./Debug";

import {
    NpcData,
    PlayerData,
    ObjectData,
    ObjectFilterMatch,
    Step,
    DamageAttributes,
} from "./Types";

const NO_DAMAGE = 0;
const NO_RENDER_SIZE = 0;

export class World extends THREE.Object3D {
    private static readonly sideLength: number = 256;
    private static readonly rotationAnimationId: number = 122;

    private objects:
        {
            [id: number]: GameObject,
        };
    private attacks: Attacks;
    private damageNumbers: DamageNumbers;
    private terrainMesh: THREE.Mesh;
    private terrainMaterial: THREE.ShaderMaterial;
    private terrainTexture: THREE.Texture | null = null;
    private lastLabelObjectId: number | null = null;
    private selectedObjectId: number | null = null;
    private zoom: number = 1;
    private renderSize: number = 0;
    private isDisposed: boolean = false;

    /* The lower-cased text of the object filter; empty when no filter is set. */
    private objectFilterText: string = "";

    /**
     * Constructs a new World object. Automatically initializes and updates
     * its containing objects using the WorldUpdater which communicates with the server via SignalR.
     * @param serverId - The id of the server where the map is hosted.
     * @param mapId - The id of the map (GUID string).
     */
    constructor(serverId: number, mapId: string) {
        super();
        this.objects = {};

        const attacksZ = 100;
        this.attacks = new Attacks();
        this.attacks.position.z = attacksZ;
        this.add(this.attacks);

        this.damageNumbers = new DamageNumbers();
        this.add(this.damageNumbers);

        const segments = 1;

        this.terrainMaterial = new THREE.ShaderMaterial(createTerrainShader());
        this.terrainMesh = new THREE.Mesh(
            new THREE.PlaneGeometry(World.sideLength, World.sideLength, segments, segments),
            this.terrainMaterial);
        this.add(this.terrainMesh);

        const textureLoader = new THREE.TextureLoader();
        textureLoader.load("terrain/" + serverId + "/" + mapId, (texture: THREE.Texture) => {
            if (this.isDisposed) {
                texture.dispose();
                return;
            }

            texture.magFilter = THREE.NearestFilter;
            this.terrainTexture = texture;
            this.terrainMaterial.uniforms.tColor.value = texture;
        });
    }

    /**
     * Updates attacks and player animations each frame.
     */
    public update(): void {
        this.attacks.update();
        const objects = this.objects;
        for (const o in objects) {
            if (objects.hasOwnProperty(o)) {
                const object = objects[o];
                if (object instanceof Player) {
                    object.update();
                }
            }
        }
    }

    /**
     * Adds a new NPC or updates an existing one.
     * @param npcData - The NPC data from the server.
     */
    public async addOrUpdateNpc(npcData: NpcData): Promise<void> {
        const obj = this.getObjectById(npcData.id);
        if (obj === undefined || obj === null) {
            const waitTimeMs = 50;
            while (attackableAlphaMapTexture === undefined) {
                await new Promise((resolve) => setTimeout(resolve, waitTimeMs));
            }

            logDebug("Adding npc", npcData);
            this.addNpc(npcData);
        } else {
            logDebug("Updating npc", npcData);
            obj.respawn(npcData);
            this.applyObjectFilter(obj);
        }
    }

    /**
     * Adds a new player or updates an existing one.
     * @param playerData - The player data from the server.
     */
    public async addOrUpdatePlayer(playerData: PlayerData): Promise<void> {
        const obj = this.getObjectById(playerData.id);
        if (obj === undefined || obj === null) {
            const waitTimeMs = 50;
            while (attackableAlphaMapTexture === undefined) {
                await new Promise((resolve) => setTimeout(resolve, waitTimeMs));
            }

            logDebug("Adding player", playerData);
            this.addPlayer(playerData);
        } else {
            logDebug("Updating player", playerData, obj.data);
            obj.respawn(playerData);
            this.applyObjectFilter(obj);
        }
    }

    /**
     * Marks an object as killed and plays its death animation.
     * @param killedObjectId - The id of the killed object.
     * @param killerObjectId - The id of the killer.
     */
    public killObject(killedObjectId: number, killerObjectId: number): void {
        const killedObject = this.getObjectById(killedObjectId);
        killedObject?.gotKilled();
    }

    /**
     * Moves an object to a new position with optional walking animation.
     * @param id - The object id.
     * @param newX - The target X coordinate.
     * @param newY - The target Y coordinate.
     * @param moveType - The movement type.
     * @param walkDelay - Delay between walk steps.
     * @param steps - Array of walk steps.
     */
    public objectMoved(id: number, newX: number, newY: number, moveType: any, walkDelay: number, steps: Step[]): void {
        const obj = this.getObjectById(id);
        obj?.moveTo(newX, newY, moveType, walkDelay, steps);
    }

    /**
     * Plays a skill animation from one object to another.
     * @param playerId - The id of the player casting the skill.
     * @param targetId - The id of the target.
     * @param skill - The skill identifier.
     */
    public addSkillAnimation(playerId: number, targetId: number, skill: number): void {
        const animating = this.getObjectById(playerId);
        const target = this.getObjectById(targetId);
        this.attacks.addAttack(animating, target);
        // todo add effect
    }

    /**
     * Plays an area skill animation at the specified coordinates.
     * @param playerId - The id of the player casting the skill.
     * @param skill - The skill identifier.
     * @param x - The target X coordinate.
     * @param y - The target Y coordinate.
     * @param rotation - The rotation of the area effect.
     */
    public addAreaSkillAnimation(playerId: number, skill: number, x: number, y: number, rotation: number): void {
        const animating = this.getObjectById(playerId);
        if (animating !== undefined && animating !== null) {
            const rotationMultiplier = 0x10;
            animating.rotateTo(rotation / rotationMultiplier);
            // todo add effect
        }
    }

    /**
     * Plays a generic animation on an object, optionally targeting another.
     * @param animatingId - The id of the object playing the animation.
     * @param animation - The animation identifier.
     * @param targetId - The id of the target, or null.
     * @param direction - The direction to rotate to.
     */
    public addAnimation(animatingId: number, animation: number, targetId: number, direction: number): void {
        const animating = this.getObjectById(animatingId);
        if (animating !== undefined && animating !== null) {
            if (animation === World.rotationAnimationId) {
                animating.rotateTo(direction);
            } else {
                const rotationMultiplier = 0x10;
                animating.rotateTo(direction / rotationMultiplier);
            }
        }

        if (targetId !== null) {
            const target = this.getObjectById(targetId);
            this.attacks.addAttack(animating, target);
            // todo add effect instead of attack
        }
    }

    /**
     * Shows the damage of a hit above the object which received it. Only hits of the selected
     * (highlighted) object are shown, so that the map stays readable while an admin watches one player.
     * @param attackerId - The id of the attacker.
     * @param targetId - The id of the object which received the damage.
     * @param healthDamage - The damage to the health of the target.
     * @param shieldDamage - The damage to the shield of the target.
     * @param attributes - The flags of the damage attributes, see DamageAttributes.
     */
    public showDamage(
        attackerId: number,
        targetId: number,
        healthDamage: number,
        shieldDamage: number,
        attributes: number): void {
        if (this.isDisposed || this.selectedObjectId === null || this.selectedObjectId !== attackerId) {
            return;
        }

        const target = this.getObjectById(targetId);
        if (target === undefined || target === null || !target.visible) {
            return;
        }

        const damage = healthDamage + shieldDamage;
        if (damage <= NO_DAMAGE) {
            return;
        }

        this.damageNumbers.show(
            target.position.x,
            target.position.y,
            damage,
            this.getDamageColor(healthDamage, shieldDamage, attributes));
    }

    /**
     * Updates the size of the labels when the map is zoomed.
     * @param zoom - The zoom factor of the camera.
     */
    public setZoom(zoom: number): void {
        this.zoom = zoom;
        this.updateTerrainPixelSize();
        this.damageNumbers.setZoom(zoom);
        for (const id in this.objects) {
            if (this.objects.hasOwnProperty(id)) {
                this.objects[id].setZoom(zoom);
            }
        }
    }

    /**
     * Cleans up all objects and releases resources.
     */
    public dispose(): void {
        if (this.isDisposed) {
            return;
        }

        this.isDisposed = true;
        this.lastLabelObjectId = null;

        for (const id in this.objects) {
            if (this.objects.hasOwnProperty(id)) {
                const object = this.objects[id];
                this.remove(object);
                object.dispose();
            }
        }

        this.objects = {};

        this.remove(this.attacks);
        this.attacks.dispose();

        this.remove(this.damageNumbers);
        this.damageNumbers.dispose();

        this.remove(this.terrainMesh);
        this.terrainMesh.geometry.dispose();
        this.terrainMaterial.dispose();
        this.terrainTexture?.dispose();
        this.terrainTexture = null;
    }

    /**
     * Sets the object filter: while its text isn't empty, only the monsters and players whose name contains it
     * are visible. The other NPCs (merchants, guards, gates and the like) stay visible. The comparison ignores
     * the case.
     * @param text - The text; an empty one shows all monsters and players again.
     */
    public setObjectFilter(text: string): void {
        this.objectFilterText = (text ?? "").trim().toLowerCase();
        for (const id in this.objects) {
            if (this.objects.hasOwnProperty(id)) {
                this.applyObjectFilter(this.objects[id]);
            }
        }
    }

    /**
     * Gets the monsters and players which match the object filter, sorted by name.
     * @returns The matching monsters and players; empty when no filter is set.
     */
    public getObjectFilterMatches(): ObjectFilterMatch[] {
        const matches: ObjectFilterMatch[] = [];
        if (this.objectFilterText === "") {
            return matches;
        }

        for (const id in this.objects) {
            if (this.objects.hasOwnProperty(id)) {
                const obj = this.objects[id];
                if (this.isFilterable(obj) && obj.visible) {
                    matches.push({
                        id: obj.data.id,
                        isPlayer: obj instanceof Player,
                        name: getDisplayName(obj.data),
                        x: obj.data.x,
                        y: obj.data.y,
                    });
                }
            }
        }

        return matches.sort((a, b) => a.name.localeCompare(b.name) || a.id - b.id);
    }

    /**
     * Highlights a player by their character name.
     * @param playerName - The character name to search for.
     * @returns True if the player was found and highlighted, false otherwise.
     */
    public highlightPlayerByName(playerName: string): boolean {
        for (const id in this.objects) {
            if (this.objects.hasOwnProperty(id)) {
                const obj = this.objects[id];
                if (obj instanceof Player && obj.data.name.includes(`Character:[${playerName}]`)) {
                    this.highlightOn(obj.data.id);
                    return true;
                }
            }
        }
        return false;
    }

    /**
     * Highlights the object with the specified id.
     * @param objectId - The id of the object to highlight.
     */
    public highlightOn(objectId: number): void {
        const player = this.getObjectById(objectId) as Player;
        if (player != null) {
            player.data = { ... player.data, isHighlighted: true };

            // The highlighted object is the selected one, however it got highlighted (clicked, selected
            // in a list or followed by its name), so its damage is shown in each case.
            this.selectedObjectId = objectId;
        }
    }

    /**
     * Removes the highlight from the object with the specified id.
     * @param objectId - The id of the object to unhighlight.
     */
    public highlightOff(objectId: number): void {
        const player = this.getObjectById(objectId) as Player;
        if (player != null) {
            player.data = { ... player.data, isHighlighted: false };
            if (this.selectedObjectId === objectId) {
                this.selectedObjectId = null;
            }
        }
    }

    /**
     * Shows an info label above the object with the specified id.
     * @param objectId - The id of the object.
     */
    public showLabel(objectId: number): void {
        this.hideLastLabel();
        const obj = this.getObjectById(objectId) as Attackable<ObjectData>;
        if (obj) {
            obj.showLabel();
            this.lastLabelObjectId = objectId;
        }
    }

    /**
     * Hides the last shown info label.
     */
    public hideLastLabel(): void {
        if (this.lastLabelObjectId !== null) {
            const obj = this.getObjectById(this.lastLabelObjectId) as Attackable<ObjectData>;
            obj?.hideLabel();
            this.lastLabelObjectId = null;
        }
    }

    /**
     * Called when the render target size changes. Updates the terrain shader pixel size.
     * @param newSize - The new render size in pixels.
     */
    public onSizeChanged(newSize: number): void {
        this.renderSize = newSize;
        this.updateTerrainPixelSize();
    }

    /**
     * Adds a new non-player-character to the map with the specified data.
     * @param data - The NPC data.
     */
    public addNpc(data: NpcData): void {
        if (this.isDisposed) {
            return;
        }

        const npc = new NPC(data);
        this.addObjectMesh(npc);
        npc.respawn(data);
        npc.setZoom(this.zoom);
        this.applyObjectFilter(npc);
    }

    /**
     * Adds a new player to the map with the specified data.
     * @param data - The player data.
     */
    public addPlayer(data: PlayerData): void {
        if (this.isDisposed) {
            return;
        }

        const player = new Player(data);
        this.addObjectMesh(player);
        player.respawn(data);
        player.setZoom(this.zoom);
        this.applyObjectFilter(player);
    }

    /**
     * Removes the object with the specified id from the map.
     * @param objectId - The id of the object to remove.
     */
    public removeObject(objectId: number): void {
        const mesh = this.objects[objectId];
        if (mesh === undefined || mesh === null) {
            return;
        }

        logDebug("Removing object", mesh.data);
        this.remove(mesh as THREE.Object3D);
        delete this.objects[objectId];
        if (this.lastLabelObjectId === objectId) {
            this.lastLabelObjectId = null;
        }

        mesh.dispose();

        if (this.selectedObjectId === objectId) {
            this.selectedObjectId = null;
        }
    }

    /**
     * Removes all objects from the map. The server calls it before it sends the whole
     * population again, e.g. after the browser reconnected.
     */
    public clear(): void {
        this.hideLastLabel();
        for (const objectId of Object.keys(this.objects)) {
            this.removeObject(Number(objectId));
        }
    }

    /**
     * Gets an object by its id.
     * @param objectId - The id of the object.
     * @returns The game object, or undefined if not found.
     */
    public getObjectById(objectId: number): GameObject {
        return this.objects[objectId];
    }

    /**
     * Shows or hides a monster or player according to the object filter. Other objects are left alone.
     * @param obj - The object.
     */
    private applyObjectFilter(obj: GameObject): void {
        if (!this.isFilterable(obj)) {
            return;
        }

        obj.visible =
            this.objectFilterText === "" ||
            getDisplayName(obj.data).toLowerCase().includes(this.objectFilterText);
        if (!obj.visible && this.lastLabelObjectId === obj.data.id) {
            this.hideLastLabel();
        }
    }

    /**
     * Determines if the object is affected by the object filter, which are monsters and players.
     * @param obj - The object.
     * @returns True for monsters and players; false for merchants, guards, gates and the like.
     */
    private isFilterable(obj: GameObject): obj is Player | NPC {
        return obj instanceof Player || (obj instanceof NPC && obj.isMonster());
    }

    /**
     * Gets the color of a damage number: special hits are highlighted, pure shield damage is blue.
     * @param healthDamage - The damage to the health of the target.
     * @param shieldDamage - The damage to the shield of the target.
     * @param attributes - The flags of the damage attributes.
     * @returns The color as CSS color string.
     */
    private getDamageColor(healthDamage: number, shieldDamage: number, attributes: number): string {
        if ((attributes & DamageAttributes.IgnoreDefense) !== DamageAttributes.Undefined) {
            return "#00FFFF";
        }

        if ((attributes & DamageAttributes.Excellent) !== DamageAttributes.Undefined) {
            return "#90EE90";
        }

        if ((attributes & DamageAttributes.Critical) !== DamageAttributes.Undefined) {
            return "#0000FF";
        }

        if ((attributes & DamageAttributes.Reflected) !== DamageAttributes.Undefined) {
            return "#FFB6C1";
        }

        if ((attributes & DamageAttributes.Poison) !== DamageAttributes.Undefined) {
            return "#006400";
        }

        return "#FF0000";
    }

    /**
     * Updates the pixel size of the terrain shader, which depends on the render size and on the zoom:
     * The edges of the terrain should be one pixel wide on the screen, however far the map is zoomed.
     */
    private updateTerrainPixelSize(): void {
        if (this.renderSize > NO_RENDER_SIZE) {
            this.terrainMaterial.uniforms.tPixelSize.value = World.sideLength / (this.renderSize * this.zoom);
        }
    }

    private addObjectMesh(mesh: GameObject): void {
        this.add(mesh);
        this.objects[mesh.data.id] = mesh;
    }
}
