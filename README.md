# goblin-avf-dsp-plugins
Audio DSP plugins for the Goblin AV Framework.

> [!NOTE]
> Compiling may produce a *CS0162: Unreachable Code Detected* warning. This is in the Crestron libraries and not part of the plugin. It can be safely ignored until Crestron provides a fix.

## LLM Use Disclosure and Rules
LLMs were used as code assistants for some of the plugins in this solution. All development follows these rules when using any LLM.

1. There will be no black-box or “one-shot” development of any kind. All code
must be understood by the developer, and all design decisions must be
justifiable. *You release it, you own it*.
2. Feature sprints will utilize the OpenSpec Framework to maintain
consistency.
3. LLM-assisted development will be focused on feature scope. Features being
added must be specific. No generalization is allowed.

    - **Good proposal Example:** Add a “Building ID” integer to room data
    objects. This property will be used to reference the Buildings table.
    Update the room details and new/edit room dialogs to show the
    building number and name of the building with the matching Building
    ID.

    - **Bad proposal example:** “Add user login to the app”.

4. Sprint designs generated through OpenSpec must be reviewed before
implementation. If a design is implemented using LLM, it will be understood
that the developer read all generated documentation and signed off on the
plan.
5. All LLM use will stay within the dev container. The LLM must not write to the
host machine.
6. LLM or any other generative AI will not be used to create images, logos, icons,
or anything other than source code specifically for application logic.

## References
- Based on the AV Framework originally build for Grand Canyon University by the same author. This version has been ported for OSS availability under the same MIT license as the original.
