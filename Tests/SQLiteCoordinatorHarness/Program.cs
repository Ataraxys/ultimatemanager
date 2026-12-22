        "Le déplacement vers le haut doit modifier uniquement l'ordre des champs du bloc.");
    Assert(blockForFieldMove.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Le déplacement doit conserver la valeur du champ.");

    Assert(viewModel.UndoStructure(), "Le déplacement d'un champ doit pouvoir être annulé.");
    var blockAfterMoveUndo = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    Assert(blockAfterMoveUndo.Fields.Select(field => field.Id).SequenceEqual(orderBeforeMove),
        "Undo doit restaurer l'ordre initial des champs.");
    Assert(blockAfterMoveUndo.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Undo doit préserver la valeur du champ déplacé.");

    Assert(viewModel.RedoStructure(), "Le déplacement d'un champ doit pouvoir être rétabli.");
    var blockAfterMoveRedo = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    Assert(blockAfterMoveRedo.Fields.Select(field => field.Id).SequenceEqual(orderAfterMove),
        "Redo doit rétablir le nouvel ordre des champs.");
    Assert(blockAfterMoveRedo.Fields.Single(field => field.Id == movedField.Id).Value == "Valeur déplacée",
        "Redo doit préserver la valeur du champ déplacé.");

    // Undo/Redo rebuilds the observable field instances. Resolve the field again
    // by its stable ID before passing it to a subsequent editing operation.
    var sourceBlockBeforeTransfer = viewModel.Blocks.Single(block => block.BlockDefinitionId == blockForFieldDelete.BlockDefinitionId);
    movedField = sourceBlockBeforeTransfer.Fields.Single(field => field.Id == movedField.Id);

    // Moving a field across blocks must preserve its identity and value and be fully undoable.
    var targetBlock = await viewModel.AddBlockAsync("Bloc de destination");
    var sourceOrderBeforeTransfer = sourceBlockBeforeTransfer.Fields.Select(field => field.Id).ToArray();
    await viewModel.MoveFieldToBlockAsync(sourceBlockBeforeTransfer, targetBlock, movedField, 0);
    Assert(sourceBlockBeforeTransfer.Fields.All(field => field.Id != movedField.Id) &&
           targetBlock.Fields.Single().Id == movedField.Id,
        "Le déplacement inter-blocs doit retirer le champ de la source et l'insérer dans la cible.");
    Assert(targetBlock.Fields.Single().Value == "Valeur déplacée",
        "Le déplacement inter-blocs doit conserver la valeur du champ.");

    Assert(viewModel.UndoStructure(), "Le déplacement inter-blocs doit pouvoir être annulé.");
    var sourceBlockAfterTransferUndo = viewModel.Blocks.Single(block => block.BlockDefinitionId == sourceBlockBeforeTransfer.BlockDefinitionId);
    var targetBlockAfterTransferUndo = viewModel.Blocks.Single(block => block.BlockDefinitionId == targetBlock.BlockDefinitionId);
    Assert(sourceBlockAfterTransferUndo.Fields.Select(field => field.Id).SequenceEqual(sourceOrderBeforeTransfer),